using Microsoft.EntityFrameworkCore;
using MobileBuyback.Api.Common;
using MobileBuyback.Api.Data;
using MobileBuyback.Api.Domain.Entities;
using MobileBuyback.Api.Domain.Enums;
using MobileBuyback.Api.Dtos;

namespace MobileBuyback.Api.Logistics;

/// <summary>
/// Who goes to the customer and who collected the phone. Assignments are never overwritten: reassigning closes the old row
/// and adds a new one, and every step is also written to the request's history.
/// </summary>
public class PickupAssignmentService(AppDbContext db, TimeProvider time)
{
    private static ApiException Refused(IEnumerable<string> messages) =>
        new(409, "Action not allowed", "This action is not allowed for the pickup in its current state.",
            new Dictionary<string, string[]> { ["pickup"] = messages.ToArray() });

    // ---------------- admin ----------------
    public async Task<PickupInfoDto> AssignAsync(int pickupId, int adminId, AssignPickupRequest req, CancellationToken ct)
    {
        var b = await db.PickupBookings.Include(x => x.BuybackRequest).Include(x => x.Assignments)
            .FirstOrDefaultAsync(x => x.Id == pickupId, ct) ?? throw ApiException.NotFound("Pickup");
        var agent = await db.AdminUsers.FirstOrDefaultAsync(a => a.Id == req.AgentId, ct);
        var problems = AssignmentRules.ValidateAssign(b.Status, agent?.Role, agent?.IsActive ?? false, b.AssignedAgentId, req.AgentId);
        if (problems.Count > 0) throw Refused(problems);

        var adminName = await db.AdminUsers.AsNoTracking().Where(a => a.Id == adminId).Select(a => a.DisplayName).FirstOrDefaultAsync(ct) ?? "Admin";
        var now = time.GetUtcNow().UtcDateTime;
        var note = string.IsNullOrWhiteSpace(req.Note) ? null : req.Note.Trim();

        var previous = b.Assignments.FirstOrDefault(a => a.Status == AssignmentStatus.Active);
        if (previous is not null) { previous.Status = AssignmentStatus.Reassigned; previous.EndedAt = now; }

        b.Assignments.Add(new PickupAssignment
        {
            AgentId = agent!.Id, AgentName = agent.DisplayName, AssignedByAdminId = adminId, AssignedByName = adminName,
            Status = AssignmentStatus.Active, Note = note,
        });
        b.AssignedAgentId = agent.Id;
        b.AssignedAgentName = agent.DisplayName;
        b.BuybackRequest!.StatusHistory.Add(new RequestStatusHistory
        {
            FromStatus = b.BuybackRequest.Status, ToStatus = b.BuybackRequest.Status, ChangedByAdminId = adminId,
            Note = (previous is null ? $"Pickup assigned to {agent.DisplayName}" : $"Pickup reassigned from {previous.AgentName} to {agent.DisplayName}")
                   + $" by {adminName}" + (note is null ? "" : $". Note: {note}"),
        });
        await db.SaveChangesAsync(ct);
        return PickupService.ToInfo(b);
    }

    public async Task<IReadOnlyList<PickupAssignmentDto>> HistoryAsync(int pickupId, CancellationToken ct)
    {
        if (!await db.PickupBookings.AnyAsync(x => x.Id == pickupId, ct)) throw ApiException.NotFound("Pickup");
        var rows = await db.PickupAssignments.AsNoTracking().Where(a => a.PickupBookingId == pickupId)
            .OrderBy(a => a.CreatedAt).ThenBy(a => a.Id).ToListAsync(ct);
        return rows.Select(a => new PickupAssignmentDto(a.Id, a.AgentId, a.AgentName, a.AssignedByName, a.Status, a.CreatedAt, a.EndedAt, a.Note)).ToList();
    }

    // ---------------- agent (sees ONLY their own pickups) ----------------
    private record Row(PickupBooking B, int RequestId, string Reference, string CustomerName, string CustomerMobile,
        string Brand, string Model, int RamGb, int StorageGb, RequestStatus Status, bool InspectionDone, bool HideMobile);

    /// <summary>"open" = assigned to me and not finished; "done" = the 30 most recent I collected.</summary>
    public async Task<IReadOnlyList<AgentPickupDto>> ListForAgentAsync(int agentId, bool done, CancellationToken ct)
    {
        IQueryable<PickupBooking> q = db.PickupBookings.AsNoTracking();
        q = done
            ? q.Where(b => b.CollectedByAdminId == agentId && b.Status == PickupStatus.Completed).OrderByDescending(b => b.CollectedAt).Take(30)
            : q.Where(b => b.AssignedAgentId == agentId && (b.Status == PickupStatus.Requested || b.Status == PickupStatus.Confirmed))
                .OrderBy(b => b.ConfirmedDate ?? b.PreferredDate).ThenBy(b => b.ConfirmedSlot ?? b.PreferredSlot).ThenBy(b => b.Id);
        var rows = await q.Select(b => new Row(b, b.BuybackRequestId, b.BuybackRequest!.Reference, b.BuybackRequest.CustomerName, b.BuybackRequest.CustomerMobile,
            b.BuybackRequest.QuoteSnapshot!.BrandName, b.BuybackRequest.QuoteSnapshot.ModelName, b.BuybackRequest.QuoteSnapshot.RamGb, b.BuybackRequest.QuoteSnapshot.StorageGb,
            b.BuybackRequest.Status, b.BuybackRequest.InspectionCompletedAt != null, b.BuybackRequest.FirstInspectedAt != null || b.Status == PickupStatus.Completed)).ToListAsync(ct);
        var canBuy = (await db.InspectionSettings.AsNoTracking().Select(x => (bool?)x.AgentCanBuy).FirstOrDefaultAsync(ct)) ?? true;
        return rows.Select(r => new AgentPickupDto(PickupService.ToInfo(r.B), r.RequestId, r.Reference, r.CustomerName, r.HideMobile ? "" : r.CustomerMobile,
            $"{r.Brand} {r.Model} {r.RamGb}/{r.StorageGb}GB", r.Status, r.InspectionDone,
            r.B.Status is PickupStatus.Requested or PickupStatus.Confirmed ? AssignmentRules.ValidateCollect(r.B.Status, r.Status, r.InspectionDone, canBuy).FirstOrDefault() : null, r.B.ArrivedAt != null)).ToList();
    }

    /// <summary>The request behind one of THIS agent's own pickups (for the inspection screen). Anything else is a 404.</summary>
    public async Task<int> RequestIdForAgentAsync(int pickupId, int agentId, CancellationToken ct)
    {
        var id = await db.PickupBookings.AsNoTracking()
            .Where(b => b.Id == pickupId && b.AssignedAgentId == agentId && (b.Status == PickupStatus.Requested || b.Status == PickupStatus.Confirmed || b.Status == PickupStatus.Completed))
            .Select(b => (int?)b.BuybackRequestId).FirstOrDefaultAsync(ct);
        return id ?? throw ApiException.NotFound("Pickup");
    }

    public async Task<PickupInfoDto> CompleteAsync(int pickupId, int agentId, string? rawNote, CancellationToken ct)
    {
        var b = await db.PickupBookings.Include(x => x.BuybackRequest).Include(x => x.Assignments)
            .FirstOrDefaultAsync(x => x.Id == pickupId, ct);
        // Same 404 whether it does not exist or belongs to someone else, so an agent cannot probe other agents' pickups.
        if (b is null || b.AssignedAgentId != agentId) throw ApiException.NotFound("Pickup");
        var canBuy = (await db.InspectionSettings.AsNoTracking().Select(x => (bool?)x.AgentCanBuy).FirstOrDefaultAsync(ct)) ?? true;
        var problems = AssignmentRules.ValidateCollect(b.Status, b.BuybackRequest!.Status, b.BuybackRequest.InspectionCompletedAt is not null, canBuy);
        if (problems.Count > 0) throw Refused(problems);

        var note = string.IsNullOrWhiteSpace(rawNote) ? null : rawNote.Trim();
        var name = await db.AdminUsers.AsNoTracking().Where(a => a.Id == agentId).Select(a => a.DisplayName).FirstAsync(ct);
        PickupCompletion.Complete(b, agentId, name, time.GetUtcNow().UtcDateTime);
        if (note is not null) b.AdminNote = note;
        b.BuybackRequest!.StatusHistory.Add(new RequestStatusHistory
        {
            FromStatus = b.BuybackRequest.Status, ToStatus = b.BuybackRequest.Status, ChangedByAdminId = agentId,
            Note = $"Pickup completed: phone collected by {name}" + (note is null ? "" : $". Note: {note}"),
        });
        await db.SaveChangesAsync(ct);
        return PickupService.ToInfo(b);
    }
}
