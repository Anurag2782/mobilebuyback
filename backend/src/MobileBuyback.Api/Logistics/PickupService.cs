using System.Globalization;
using Microsoft.EntityFrameworkCore;
using MobileBuyback.Api.Admin;
using MobileBuyback.Api.Common;
using MobileBuyback.Api.Data;
using MobileBuyback.Api.Domain.Entities;
using MobileBuyback.Api.Domain.Enums;
using MobileBuyback.Api.Dtos;

namespace MobileBuyback.Api.Logistics;

public class PickupService(AppDbContext db, TimeProvider time)
{
    private const string DateFormat = "yyyy-MM-dd";
    private static string D(DateOnly d) => d.ToString(DateFormat, CultureInfo.InvariantCulture);

    private async Task<PickupSettings> SettingsRowAsync(CancellationToken ct) =>
        await db.PickupSettings.FirstOrDefaultAsync(ct) ?? throw new InvalidOperationException("Pickup settings are missing.");

    private static PickupSettingsView View(PickupSettings s) => new(s.PickupEnabled, s.SameDayEnabled, s.SameDayCutoffHour, s.NextDayEnabled, s.Slots, s.MinHoursBeforeSlot);

    // ---------------- public ----------------
    public async Task<PickupOptionsResponse> OptionsAsync(CancellationToken ct)
    {
        var view = View(await SettingsRowAsync(ct));
        var days = PickupSlots.Options(time.GetUtcNow().UtcDateTime, view);
        return new PickupOptionsResponse(view.PickupEnabled && days.Count > 0,
            days.Select(d => new PickupDayDto(D(d.Date), d.Label, d.Slots.Select(s => new PickupSlotDto(s.Id, s.Label)).ToList())).ToList());
    }

    /// <summary>Checks everything the customer chose and builds the booking. Throws a 400 with clear messages if anything is wrong.</summary>
    public async Task<PickupBooking> BuildBookingAsync(PickupRequestDto dto, CancellationToken ct)
    {
        var errors = new List<string>();
        var settings = View(await SettingsRowAsync(ct));
        if (!settings.PickupEnabled) throw ApiException.Validation("pickup", "Home pickup is not available right now. Please visit the store.");

        errors.AddRange(PickupRules.ValidateAddress(dto.AddressLine, dto.Landmark));
        var pin = PincodeRules.Normalize(dto.Pincode);
        if (pin is null) errors.Add("Enter a valid 6-digit pincode.");
        else if (!await db.ServiceablePincodes.AnyAsync(p => p.Pincode == pin && p.IsActive, ct))
            errors.Add("Sorry, home pickup is not available at this pincode. You can visit the store instead.");

        PickupSlot? slot = null; DateOnly date = default;
        if (!DateOnly.TryParseExact(dto.Date, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out date)) errors.Add("Choose a pickup date.");
        else
        {
            slot = PickupSlots.Find(PickupSlots.Options(time.GetUtcNow().UtcDateTime, settings), date, dto.Slot);
            if (slot is null) errors.Add("That pickup time is no longer available. Please choose another.");
        }
        if (errors.Count > 0) throw ApiException.Validation("pickup", errors.ToArray());

        return new PickupBooking
        {
            AddressLine = dto.AddressLine.Trim(), Landmark = string.IsNullOrWhiteSpace(dto.Landmark) ? null : dto.Landmark.Trim(),
            Pincode = pin!, PreferredDate = date, PreferredSlot = slot!.Id, Status = PickupStatus.Requested,
        };
    }

    public static PickupSummaryDto Summary(PickupBooking b) =>
        new(D(b.PreferredDate), PickupSlots.LabelFor(b.PreferredSlot), b.AddressLine, b.Pincode, b.Status);

    // ---------------- admin ----------------
    public static PickupInfoDto ToInfo(PickupBooking b) => new(b.Id, b.AddressLine, b.Landmark, b.Pincode, D(b.PreferredDate), b.PreferredSlot,
        PickupSlots.LabelFor(b.PreferredSlot), b.Status, b.ConfirmedDate is { } cd ? D(cd) : null, b.ConfirmedSlot,
        b.ConfirmedSlot is null ? null : PickupSlots.LabelFor(b.ConfirmedSlot), b.AdminNote, b.ConfirmedAt,
        b.AssignedAgentId, b.AssignedAgentName, b.CollectedByName, b.CollectedAt);

    private record Row(PickupBooking B, int RequestId, string Reference, string CustomerName, string CustomerMobile, string City,
        string Brand, string Model, int RamGb, int StorageGb, RequestStatus RequestStatus, DateTime CreatedAt);

    public async Task<PagedResult<PickupListItemDto>> ListAsync(PickupStatus? status, string? date, int? page, int? pageSize, CancellationToken ct)
    {
        var paging = PageRequest.Normalize(page, pageSize);
        IQueryable<PickupBooking> q = db.PickupBookings.AsNoTracking();
        if (status is not null) q = q.Where(b => b.Status == status);
        if (!string.IsNullOrWhiteSpace(date))
        {
            if (!DateOnly.TryParseExact(date, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)) throw ApiException.Validation("date", "Use the date format yyyy-MM-dd.");
            q = q.Where(b => b.ConfirmedDate == d || (b.ConfirmedDate == null && b.PreferredDate == d));
        }
        var total = await q.CountAsync(ct);
        var rows = await q.OrderByDescending(b => b.Status == PickupStatus.Requested).ThenBy(b => b.PreferredDate).ThenBy(b => b.Id)
            .Skip(paging.Skip).Take(paging.PageSize)
            .Select(b => new Row(b, b.BuybackRequestId, b.BuybackRequest!.Reference, b.BuybackRequest.CustomerName, b.BuybackRequest.CustomerMobile, b.BuybackRequest.City,
                b.BuybackRequest.QuoteSnapshot!.BrandName, b.BuybackRequest.QuoteSnapshot.ModelName, b.BuybackRequest.QuoteSnapshot.RamGb,
                b.BuybackRequest.QuoteSnapshot.StorageGb, b.BuybackRequest.Status, b.BuybackRequest.CreatedAt))
            .ToListAsync(ct);
        var items = rows.Select(r => new PickupListItemDto(ToInfo(r.B), r.RequestId, r.Reference, r.CustomerName, r.CustomerMobile, r.City,
            $"{r.Brand} {r.Model} {r.RamGb}/{r.StorageGb}GB", r.RequestStatus, r.CreatedAt)).ToList();
        return new PagedResult<PickupListItemDto>(items, paging.Page, paging.PageSize, total);
    }

    /// <summary>The owner confirms, reschedules, completes or cancels a pickup. Everything is also noted in the request's history.</summary>
    public async Task<PickupInfoDto> UpdateAsync(int pickupId, int adminId, UpdatePickupRequest req, CancellationToken ct)
    {
        var b = await db.PickupBookings.Include(x => x.BuybackRequest).Include(x => x.Assignments).FirstOrDefaultAsync(x => x.Id == pickupId, ct) ?? throw ApiException.NotFound("Pickup");
        var settings = View(await SettingsRowAsync(ct));
        PickupSlots.TryParse(settings.Slots, out var slots, out _);
        var today = DateOnly.FromDateTime(PickupSlots.ToIst(time.GetUtcNow().UtcDateTime));

        DateOnly? date = null;
        if (!string.IsNullOrWhiteSpace(req.ConfirmedDate))
        {
            if (!DateOnly.TryParseExact(req.ConfirmedDate, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)) throw ApiException.Validation("confirmedDate", "Use the date format yyyy-MM-dd.");
            date = d;
        }
        var problems = PickupRules.ValidateUpdate(b.Status, req.Status, date, req.ConfirmedSlot, req.Note, today, slots);
        if (problems.Count > 0) throw new ApiException(409, "Action not allowed", "This pickup change is not allowed.", new Dictionary<string, string[]> { ["pickup"] = problems.ToArray() });

        var note = string.IsNullOrWhiteSpace(req.Note) ? null : req.Note.Trim();
        var before = b.Status;
        string history;
        if (req.Status == PickupStatus.Confirmed)
        {
            b.ConfirmedDate = date; b.ConfirmedSlot = req.ConfirmedSlot; b.ConfirmedByAdminId = adminId; b.ConfirmedAt = time.GetUtcNow().UtcDateTime;
            history = $"Pickup {(before == PickupStatus.Confirmed ? "rescheduled" : "confirmed")} for {D(date!.Value)}, {PickupSlots.LabelFor(req.ConfirmedSlot)}";
        }
        else if (req.Status == PickupStatus.Completed)
        {
            // Credit the agent who was assigned (they went to the customer); with nobody assigned, credit whoever clicked.
            if (b.BuybackRequest!.Status is RequestStatus.Rejected or RequestStatus.Cancelled)
                throw new ApiException(409, "Action not allowed", "This pickup change is not allowed.", new Dictionary<string, string[]>
                    { ["pickup"] = new[] { $"The request is {b.BuybackRequest.Status.ToString().ToLowerInvariant()}, so the phone cannot be marked collected. Reopen the request first if this was a mistake." } });
            var actor = await db.AdminUsers.AsNoTracking().Where(a => a.Id == adminId).Select(a => a.DisplayName).FirstOrDefaultAsync(ct) ?? "Admin";
            PickupCompletion.Complete(b, adminId, actor, time.GetUtcNow().UtcDateTime);
            history = $"Pickup completed (phone collected by {b.CollectedByName})";
        }
        else
        {
            PickupCompletion.EndAssignment(b, AssignmentStatus.Cancelled, time.GetUtcNow().UtcDateTime);
            history = "Pickup cancelled";
        }
        if (note is not null) b.AdminNote = note;
        b.Status = req.Status;
        b.BuybackRequest!.StatusHistory.Add(new RequestStatusHistory
        {
            FromStatus = b.BuybackRequest.Status, ToStatus = b.BuybackRequest.Status, ChangedByAdminId = adminId,
            Note = history + (note is null ? "" : $". Note: {note}")
        });
        await db.SaveChangesAsync(ct);
        return ToInfo(b);
    }

    // ---------------- settings ----------------
    private static PickupSettingsDto ToDto(PickupSettings s) => new(s.PickupEnabled, s.SameDayEnabled, s.SameDayCutoffHour, s.NextDayEnabled,
        s.Slots.Split('|', StringSplitOptions.RemoveEmptyEntries).ToList(), s.MinHoursBeforeSlot);

    public async Task<PickupSettingsDto> GetSettingsAsync(CancellationToken ct) => ToDto(await SettingsRowAsync(ct));

    public async Task<PickupSettingsDto> SaveSettingsAsync(SavePickupSettingsRequest req, CancellationToken ct)
    {
        var joined = string.Join('|', req.Slots.Select(s => s.Trim()).Where(s => s.Length > 0));
        var view = new PickupSettingsView(req.PickupEnabled, req.SameDayEnabled, req.SameDayCutoffHour, req.NextDayEnabled, joined, req.MinHoursBeforeSlot);
        var errors = PickupSlots.ValidateSettings(view);
        if (errors.Count > 0) throw ApiException.Validation("settings", errors.ToArray());
        var s = await SettingsRowAsync(ct);
        s.PickupEnabled = req.PickupEnabled; s.SameDayEnabled = req.SameDayEnabled; s.SameDayCutoffHour = req.SameDayCutoffHour;
        s.NextDayEnabled = req.NextDayEnabled; s.Slots = joined; s.MinHoursBeforeSlot = req.MinHoursBeforeSlot;
        await db.SaveChangesAsync(ct);
        return ToDto(s);
    }
}
