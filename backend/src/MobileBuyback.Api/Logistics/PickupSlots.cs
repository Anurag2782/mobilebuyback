using System.Globalization;
using System.Text.RegularExpressions;

namespace MobileBuyback.Api.Logistics;

public record PickupSlot(string Id, string Label, int StartMinutes, int EndMinutes);
public record PickupSettingsView(bool PickupEnabled, bool SameDayEnabled, int SameDayCutoffHour, bool NextDayEnabled, string Slots, int MinHoursBeforeSlot);
public record PickupDay(DateOnly Date, string Label, IReadOnlyList<PickupSlot> Slots);

/// <summary>
/// Which pickup days and time slots a customer may choose. Pure logic. India has no daylight saving,
/// so "India time" is simply UTC + 5:30 (no time-zone database needed on the server).
/// </summary>
public static partial class PickupSlots
{
    public static readonly TimeSpan IstOffset = TimeSpan.FromMinutes(330);
    public static DateTime ToIst(DateTime utc) => DateTime.SpecifyKind(utc, DateTimeKind.Utc).Add(IstOffset);

    [GeneratedRegex(@"^(\d{2}):(\d{2})-(\d{2}):(\d{2})$")] private static partial Regex SlotPattern();

    public static string FormatTime(int minutes)
    {
        var h = minutes / 60; var m = minutes % 60;
        var h12 = h % 12 == 0 ? 12 : h % 12;
        return $"{h12}:{m:00} {(h < 12 ? "AM" : "PM")}";
    }

    public static string FormatLabel(int start, int end) => $"{FormatTime(start)} - {FormatTime(end)}";

    /// <summary>Parses "10:00-13:00|13:00-16:00". Returns false with a message for anything unusual.</summary>
    public static bool TryParse(string? text, out List<PickupSlot> slots, out string error)
    {
        slots = new List<PickupSlot>(); error = "";
        var parts = (text ?? "").Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length is < 1 or > 8) { error = "Add between 1 and 8 time slots."; return false; }
        foreach (var part in parts)
        {
            var m = SlotPattern().Match(part);
            if (!m.Success) { error = $"\"{part}\" is not a valid slot. Use the form 10:00-13:00."; return false; }
            int Min(int g1, int g2) => int.Parse(m.Groups[g1].Value, CultureInfo.InvariantCulture) * 60 + int.Parse(m.Groups[g2].Value, CultureInfo.InvariantCulture);
            var start = Min(1, 2); var end = Min(3, 4);
            if (start >= 24 * 60 || end > 24 * 60 || m.Groups[2].Value.CompareTo("59") > 0 || m.Groups[4].Value.CompareTo("59") > 0) { error = $"\"{part}\" has an invalid time."; return false; }
            if (end <= start) { error = $"\"{part}\": the end time must be after the start time."; return false; }
            if (slots.Any(s => s.Id == part)) { error = $"\"{part}\" is listed twice."; return false; }
            slots.Add(new PickupSlot(part, FormatLabel(start, end), start, end));
        }
        return true;
    }

    public static List<string> ValidateSettings(PickupSettingsView s)
    {
        var errors = new List<string>();
        if (!TryParse(s.Slots, out _, out var slotError)) errors.Add(slotError);
        if (s.SameDayCutoffHour is < 0 or > 23) errors.Add("The same-day cut-off hour must be between 0 and 23.");
        if (s.MinHoursBeforeSlot is < 0 or > 12) errors.Add("The minimum notice must be between 0 and 12 hours.");
        if (s.PickupEnabled && !s.SameDayEnabled && !s.NextDayEnabled) errors.Add("Switch on same-day or next-day pickup (or switch pickup off).");
        return errors;
    }

    /// <summary>The days and slots on offer right now.</summary>
    public static List<PickupDay> Options(DateTime nowUtc, PickupSettingsView s)
    {
        var days = new List<PickupDay>();
        if (!s.PickupEnabled || !TryParse(s.Slots, out var slots, out _)) return days;
        var nowIst = ToIst(nowUtc);
        var today = DateOnly.FromDateTime(nowIst);

        if (s.SameDayEnabled && nowIst.Hour < s.SameDayCutoffHour)
        {
            var earliest = nowIst.TimeOfDay.TotalMinutes + s.MinHoursBeforeSlot * 60;
            var left = slots.Where(x => x.StartMinutes >= earliest).ToList();
            if (left.Count > 0) days.Add(new PickupDay(today, "Today", left));
        }
        if (s.NextDayEnabled) days.Add(new PickupDay(today.AddDays(1), "Tomorrow", slots));
        return days;
    }

    /// <summary>"10:00-13:00" -> "10:00 AM - 1:00 PM". Unknown text is returned unchanged.</summary>
    public static string LabelFor(string? slotId) =>
        slotId is not null && TryParse(slotId, out var one, out _) && one.Count == 1 ? one[0].Label : slotId ?? "";

    public static PickupSlot? Find(IEnumerable<PickupDay> days, DateOnly date, string slotId) =>
        days.FirstOrDefault(d => d.Date == date)?.Slots.FirstOrDefault(x => x.Id == slotId);
}
