using MobileBuyback.Api.Domain.Enums;

namespace MobileBuyback.Api.Logistics;

public static class PickupRules
{
    public static List<string> ValidateAddress(string? address, string? landmark)
    {
        var errors = new List<string>();
        var a = address?.Trim() ?? "";
        if (a.Length < 10) errors.Add("Please enter the full pickup address (house/flat, street, area), at least 10 characters.");
        else if (a.Length > 300) errors.Add("The address is too long (maximum 300 characters).");
        if (landmark is { Length: > 100 }) errors.Add("The landmark is too long (maximum 100 characters).");
        return errors;
    }

    /// <summary>Requested -> Confirmed | Cancelled;  Confirmed -> Confirmed (reschedule) | Completed | Cancelled. Completed/Cancelled are final.</summary>
    public static bool CanMove(PickupStatus from, PickupStatus to) => (from, to) switch
    {
        (PickupStatus.Requested, PickupStatus.Confirmed) => true,
        (PickupStatus.Requested, PickupStatus.Cancelled) => true,
        (PickupStatus.Confirmed, PickupStatus.Confirmed) => true,
        (PickupStatus.Confirmed, PickupStatus.Completed) => true,
        (PickupStatus.Confirmed, PickupStatus.Cancelled) => true,
        _ => false,
    };

    public static List<string> ValidateUpdate(PickupStatus from, PickupStatus to, DateOnly? date, string? slotId, string? note,
        DateOnly todayIst, IReadOnlyCollection<PickupSlot> configuredSlots)
    {
        var errors = new List<string>();
        if (!CanMove(from, to)) { errors.Add($"A pickup cannot move from {from} to {to}."); return errors; }
        if (to == PickupStatus.Confirmed)
        {
            if (date is null) errors.Add("Choose the confirmed pickup date.");
            else if (date < todayIst) errors.Add("The pickup date cannot be in the past.");
            else if (date > todayIst.AddDays(14)) errors.Add("The pickup date is too far ahead (maximum 14 days).");
            if (string.IsNullOrWhiteSpace(slotId) || configuredSlots.All(s => s.Id != slotId)) errors.Add("Choose one of the time slots.");
        }
        if (to == PickupStatus.Cancelled && string.IsNullOrWhiteSpace(note)) errors.Add("Please write why the pickup is cancelled.");
        if (note is { Length: > 1000 }) errors.Add("The note is too long (maximum 1000 characters).");
        return errors;
    }
}
