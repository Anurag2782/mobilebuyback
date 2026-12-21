using Microsoft.EntityFrameworkCore;
using MobileBuyback.Api.Admin;
using MobileBuyback.Api.Common;
using MobileBuyback.Api.Data;
using MobileBuyback.Api.Domain.Entities;
using MobileBuyback.Api.Domain.Enums;
using MobileBuyback.Api.Dtos;
using MobileBuyback.Api.Invoicing;
using MobileBuyback.Api.Quotes;

namespace MobileBuyback.Api.Logistics;

/// <summary>
/// Lets the pickup agent do the whole purchase at the customer's door: offer, customer accepts, payment, complete, bill.
/// It uses exactly the same rules as the owner's screens (inspection first, reason when the offer differs from the inspected value,
/// payments must add up, no skipping steps). The owner can switch it off and can set a limit for the agent's own offers.
/// </summary>
public class AgentSaleService(AppDbContext db, AdminWorkflowService workflow, InspectionService inspections, InvoiceService invoices, TimeProvider time)
{
    private static readonly RequestStatus[] AgentStatuses = { RequestStatus.Accepted, RequestStatus.Rejected, RequestStatus.Cancelled, RequestStatus.Completed, RequestStatus.UnderReview };

    private static ApiException Refused(string field, string message) =>
        new(409, "Action not allowed", "This action is not allowed for the request in its current state.", new Dictionary<string, string[]> { [field] = new[] { message } });

    private async Task<(PickupBooking Booking, InspectionRequirementsDto Settings)> OpenAsync(int pickupId, int agentId, bool mustBeAllowedToBuy, CancellationToken ct)
    {
        var b = await db.PickupBookings.Include(x => x.Assignments).Include(x => x.BuybackRequest)
            .FirstOrDefaultAsync(x => x.Id == pickupId, ct);
        // Same 404 for "does not exist" and "belongs to someone else" or "cancelled".
        if (b is null || b.AssignedAgentId != agentId || b.Status == PickupStatus.Cancelled) throw ApiException.NotFound("Pickup");
        var settings = await inspections.GetSettingsAsync(ct);
        if (mustBeAllowedToBuy && !settings.AgentCanBuy) throw Refused("sale", "The owner has not allowed agents to buy phones. Please call the owner.");
        return (b, settings);
    }

    public async Task<AgentSaleDto> GetAsync(int pickupId, int agentId, CancellationToken ct)
    {
        var (b, settings) = await OpenAsync(pickupId, agentId, false, ct);
        var r = await db.BuybackRequests.AsNoTracking().Include(x => x.Payments).Include(x => x.Invoice).FirstAsync(x => x.Id == b.BuybackRequestId, ct);
        if (!settings.AgentCanBuy)
            return new AgentSaleDto(r.Id, r.Reference, r.Status, false, 0, null, false, null, null, null, 0, Array.Empty<PaymentDto>(), Array.Empty<RequestStatus>(), null, false, null, null, false, null);

        DateTime? reopenUntil = null; var canReopen = false;
        if (r.Status == RequestStatus.Rejected)
        {
            var rejectedAt = await db.RequestStatusHistory.AsNoTracking().Where(h => h.BuybackRequestId == r.Id && h.ToStatus == RequestStatus.Rejected).MaxAsync(h => (DateTime?)h.CreatedAt, ct);
            reopenUntil = ReopenRules.Deadline(rejectedAt, settings.AgentReopenHours);
            canReopen = reopenUntil is { } until && time.GetUtcNow().UtcDateTime <= until;
        }
        var allowed = StatusTransitions.ManuallySettable(r.Status).Where(AgentStatuses.Contains).ToList();
        var payments = r.Payments.OrderBy(p => p.PaidAt).Select(p => new PaymentDto(p.Id, p.Amount, p.Method, p.PaymentReference, p.PaidAt, p.Notes)).ToList();
        return new AgentSaleDto(r.Id, r.Reference, r.Status, true, r.EstimatedAmount, r.InspectedAmount, r.InspectionCompletedAt is not null,
            r.FinalOfferAmount, r.FinalOfferReason, settings.AgentMaxOffer, payments.Sum(p => p.Amount), payments, allowed,
            r.Invoice?.Number, r.Invoice?.EmailedAt is not null, r.Invoice?.EmailError, r.CustomerEmail, canReopen, reopenUntil);
    }

    public async Task<AgentSaleDto> SetOfferAsync(int pickupId, int agentId, SetOfferRequest body, CancellationToken ct)
    {
        var (b, settings) = await OpenAsync(pickupId, agentId, true, ct);
        if (settings.AgentMaxOffer is { } cap && body.Amount > cap)
            throw ApiException.Validation("offer", $"The most you can offer on your own is Rs {cap:0.##}. Please call the owner for a higher offer.");
        await workflow.SetOfferAsync(b.BuybackRequestId, agentId, body.Amount, body.Reason, ct);
        return await GetAsync(pickupId, agentId, ct);
    }

    public async Task<AgentSaleDto> SetStatusAsync(int pickupId, int agentId, ChangeStatusRequest body, CancellationToken ct)
    {
        var (b, _) = await OpenAsync(pickupId, agentId, true, ct);
        if (!AgentStatuses.Contains(body.Status)) throw Refused("status", "Agents can set: Accepted, Rejected, Cancelled, Completed, or back to Under review to change the offer.");
        // Completing the purchase also finishes the pickup (the phone is now in the agent's hands). This is prepared BEFORE the status change,
        // so the bill that is issued at Completed already says who collected the phone; both are saved together, or neither is.
        if (body.Status == RequestStatus.Completed && b.Status is PickupStatus.Requested or PickupStatus.Confirmed)
        {
            var name = await db.AdminUsers.AsNoTracking().Where(a => a.Id == agentId).Select(a => a.DisplayName).FirstAsync(ct);
            PickupCompletion.Complete(b, agentId, name, time.GetUtcNow().UtcDateTime);
            b.BuybackRequest!.StatusHistory.Add(new RequestStatusHistory
            {
                FromStatus = b.BuybackRequest.Status, ToStatus = b.BuybackRequest.Status, ChangedByAdminId = agentId,
                Note = $"Pickup completed: phone bought and collected by {name}",
            });
        }
        await workflow.ChangeStatusAsync(b.BuybackRequestId, agentId, body.Status, body.Note, ct);
        return await GetAsync(pickupId, agentId, ct);
    }

    public async Task<AgentSaleDto> AddPaymentAsync(int pickupId, int agentId, AddPaymentRequest body, CancellationToken ct)
    {
        var (b, _) = await OpenAsync(pickupId, agentId, true, ct);
        await workflow.AddPaymentAsync(b.BuybackRequestId, agentId, body, ct);
        return await GetAsync(pickupId, agentId, ct);
    }

    /// <summary>Email the bill (again) to the customer, optionally to a corrected address.</summary>
    public async Task<AgentSaleDto> SendBillAsync(int pickupId, int agentId, string? email, CancellationToken ct)
    {
        var (b, _) = await OpenAsync(pickupId, agentId, true, ct);
        await invoices.SendAsync(b.BuybackRequestId, agentId, email, ct);
        return await GetAsync(pickupId, agentId, ct);
    }

    /// <summary>The customer said no by mistake: reopen the offer (only within the hours the owner allows).</summary>
    public async Task<AgentSaleDto> ReopenAsync(int pickupId, int agentId, string? reason, CancellationToken ct)
    {
        var (b, _) = await OpenAsync(pickupId, agentId, true, ct);
        await workflow.ReopenAsync(b.BuybackRequestId, agentId, false, reason, ct);
        return await GetAsync(pickupId, agentId, ct);
    }

    /// <summary>The customer declined and the agent leaves empty-handed: close the pickup so it leaves the to-do list.</summary>
    public async Task<PickupInfoDto> ClosePickupAsync(int pickupId, int agentId, string? note, CancellationToken ct)
    {
        var (b, _) = await OpenAsync(pickupId, agentId, false, ct);
        var request = b.BuybackRequest!;
        if (request.Status is not (RequestStatus.Rejected or RequestStatus.Cancelled))
            throw Refused("pickup", "A pickup can only be closed after the customer has said no.");
        if (b.Status is not (PickupStatus.Requested or PickupStatus.Confirmed))
            throw Refused("pickup", $"This pickup is already {b.Status.ToString().ToLowerInvariant()}.");

        var name = await db.AdminUsers.AsNoTracking().Where(a => a.Id == agentId).Select(a => a.DisplayName).FirstAsync(ct);
        var clean = string.IsNullOrWhiteSpace(note) ? "The customer declined; nothing was collected." : note.Trim();
        PickupCompletion.EndAssignment(b, AssignmentStatus.Cancelled, time.GetUtcNow().UtcDateTime);
        b.Status = PickupStatus.Cancelled;
        b.AdminNote = clean;
        request.StatusHistory.Add(new RequestStatusHistory { FromStatus = request.Status, ToStatus = request.Status, ChangedByAdminId = agentId, Note = $"Pickup closed by {name}: {clean}" });
        await db.SaveChangesAsync(ct);
        return PickupService.ToInfo(b);
    }
}
