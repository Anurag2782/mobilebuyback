using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MobileBuyback.Api.Common;
using MobileBuyback.Api.Data;
using MobileBuyback.Api.Domain.Entities;
using MobileBuyback.Api.Domain.Enums;
using MobileBuyback.Api.Dtos;
using MobileBuyback.Api.Quotes;

namespace MobileBuyback.Api.Admin;

/// <summary>
/// Final offer, status changes and payment records. Every change also writes a status-history row,
/// and request + history + payment are saved together in one database transaction.
/// </summary>
public class AdminWorkflowService(AppDbContext db, AdminRequestService requests, TimeProvider time, IOptions<InspectionOptions> inspection,
    MobileBuyback.Api.Invoicing.InvoiceService invoices, MobileBuyback.Api.Quotes.SaleCheckService checks)
{
    private static string Rs(decimal v) => "Rs " + v.ToString("0.##", CultureInfo.InvariantCulture);

    private async Task<BuybackRequest> LoadAsync(int id, CancellationToken ct) =>
        await db.BuybackRequests.Include(r => r.Payments).FirstOrDefaultAsync(r => r.Id == id, ct)
        ?? throw ApiException.NotFound("Request");

    private static ApiException Refused(string field, IEnumerable<string> messages) =>
        new(409, "Action not allowed", "This action is not allowed for the request in its current state.",
            new Dictionary<string, string[]> { [field] = messages.ToArray() });

    public async Task<RequestDetailDto> SetOfferAsync(int id, int adminId, decimal amount, string? reason, CancellationToken ct)
    {
        var r = await LoadAsync(id, ct);
        if (!OfferRules.StatusAllows(r.Status))
            throw Refused("status", new[] { $"A final offer cannot be changed while the request is {r.Status}." });
        if (inspection.Value.RequiredBeforeOffer && r.InspectionCompletedAt is null)
            throw Refused("inspection", new[] { "Complete the phone inspection (every mandatory question answered) before making a final offer." });
        // After inspection the recalculated value is the yardstick; before it, the estimate the customer saw.
        var inspected = r.InspectedAmount;
        var yardstick = inspected ?? r.EstimatedAmount;
        var problems = OfferRules.Validate(amount, yardstick, reason, inspected is null ? "estimate" : "inspected value");
        if (problems.Count > 0) throw ApiException.Validation("offer", problems.ToArray());

        var now = time.GetUtcNow().UtcDateTime;
        var cleanReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        // An offer equal to the inspected value needs no typing, but the customer should see why it differs from the online estimate.
        if (cleanReason is null && inspected is { } iv && amount == iv && iv != r.EstimatedAmount)
            cleanReason = "Recalculated after the phone was checked at inspection.";
        var from = r.Status;
        var wasUpdate = r.FinalOfferAmount is not null;

        r.FinalOfferAmount = amount;                 // EstimatedAmount stays untouched: both numbers are preserved
        r.FinalOfferReason = cleanReason;
        r.FinalOfferAt = now;
        r.FinalOfferByAdminId = adminId;
        r.Status = RequestStatus.OfferMade;
        r.StatusHistory.Add(new RequestStatusHistory
        {
            FromStatus = from, ToStatus = RequestStatus.OfferMade, ChangedByAdminId = adminId,
            Note = $"{(wasUpdate ? "Final offer updated to" : "Final offer made:")} {Rs(amount)} (estimate was {Rs(r.EstimatedAmount)}" + (inspected is null ? ")" : $", inspected value {Rs(inspected.Value)})")
                   + (cleanReason is null ? "" : $". Reason: {cleanReason}")
        });
        await db.SaveChangesAsync(ct);
        return await requests.GetAsync(id, ct);
    }

    public async Task<RequestDetailDto> ChangeStatusAsync(int id, int adminId, RequestStatus to, string? note, CancellationToken ct)
    {
        var r = await LoadAsync(id, ct);
        var paid = r.Payments.Sum(p => p.Amount);
        var problems = StatusChangeRules.Validate(r.Status, to, note, r.FinalOfferAmount, paid);
        if (problems.Count > 0) throw Refused("status", problems);

        if (to == RequestStatus.Completed) await checks.EnsureIdAsync(r, ct);
        var from = r.Status;
        r.Status = to;
        r.StatusHistory.Add(new RequestStatusHistory
        {
            FromStatus = from, ToStatus = to, ChangedByAdminId = adminId,
            Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim()
        });
        await db.SaveChangesAsync(ct);
        // Completed (paid in full) = the purchase is finished: issue the bill and email it. A failure here never undoes the status change.
        if (to == RequestStatus.Completed) await invoices.IssueAndSendQuietlyAsync(id, ct);
        return await requests.GetAsync(id, ct);
    }

    public async Task<RequestDetailDto> AddPaymentAsync(int id, int adminId, AddPaymentRequest body, CancellationToken ct)
    {
        var r = await LoadAsync(id, ct);
        if (!PaymentRules.StatusAllows(r.Status))
            throw Refused("status", new[] { "Payments can only be recorded after the customer has accepted the offer." });

        await checks.EnsureIdAsync(r, ct);
        await checks.EnsurePaymentCodeAsync(r, ct);
        var now = time.GetUtcNow().UtcDateTime;
        var paidAt = PaymentRules.NormalizePaidAt(body.PaidAt, now);
        var reference = string.IsNullOrWhiteSpace(body.PaymentReference) ? null : body.PaymentReference.Trim();
        var problems = PaymentRules.Validate(body.Amount, body.Method, reference, paidAt, now, r.FinalOfferAmount,
            r.Payments.Sum(p => p.Amount));
        if (problems.Count > 0) throw ApiException.Validation("payment", problems.ToArray());

        // Protects against a double-click / retry recording the same transfer twice.
        if (reference is not null && r.Payments.Any(p => string.Equals(p.PaymentReference, reference, StringComparison.OrdinalIgnoreCase)))
            throw new ApiException(409, "Duplicate payment", "A payment with this reference is already recorded for this request.");

        r.Payments.Add(new PaymentRecord
        {
            Amount = body.Amount, Method = body.Method, PaymentReference = reference, PaidAt = paidAt,
            Notes = string.IsNullOrWhiteSpace(body.Notes) ? null : body.Notes.Trim(), RecordedByAdminId = adminId
        });
        r.StatusHistory.Add(new RequestStatusHistory
        {
            FromStatus = r.Status, ToStatus = r.Status, ChangedByAdminId = adminId,
            Note = $"Payment recorded: {Rs(body.Amount)} by {body.Method}" + (reference is null ? "" : $" (ref {reference})")
        });
        await db.SaveChangesAsync(ct);
        return await requests.GetAsync(id, ct);
    }

    /// <summary>
    /// Reopens a request whose offer was rejected (for example by mistake). The owner can do it at any time; an agent only within the hours the owner
    /// allows (Inspection requirements). The request goes back to Under review so the offer can be changed; everything is recorded in the history.
    /// </summary>
    public async Task<RequestDetailDto> ReopenAsync(int id, int adminId, bool isOwner, string? reason, CancellationToken ct)
    {
        var r = await db.BuybackRequests.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw ApiException.NotFound("Request");
        var hours = (await db.InspectionSettings.AsNoTracking().Select(x => (int?)x.AgentReopenHours).FirstOrDefaultAsync(ct)) ?? 24;
        var rejectedAt = await db.RequestStatusHistory.Where(h => h.BuybackRequestId == id && h.ToStatus == RequestStatus.Rejected).MaxAsync(h => (DateTime?)h.CreatedAt, ct);
        var problems = ReopenRules.Validate(r.Status, rejectedAt, time.GetUtcNow().UtcDateTime, isOwner, hours, reason);
        if (problems.Count > 0) throw Refused("status", problems);

        var name = await db.AdminUsers.AsNoTracking().Where(a => a.Id == adminId).Select(a => a.DisplayName).FirstOrDefaultAsync(ct) ?? "Staff";
        r.Status = RequestStatus.UnderReview;
        var note = $"Reopened by {name} ({(isOwner ? "owner" : "pickup agent")}): {reason!.Trim()}";
        r.StatusHistory.Add(new RequestStatusHistory { FromStatus = RequestStatus.Rejected, ToStatus = RequestStatus.UnderReview, ChangedByAdminId = adminId, Note = note.Length > 1000 ? note[..1000] : note });
        await db.SaveChangesAsync(ct);
        return await requests.GetAsync(id, ct);
    }
}
