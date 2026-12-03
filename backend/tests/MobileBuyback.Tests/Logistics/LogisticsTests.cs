using MobileBuyback.Api.Domain.Enums;
using MobileBuyback.Api.Logistics;
using Xunit;

namespace MobileBuyback.Tests.Logistics;

public class PincodeRulesTests
{
    [Fact] public void Six_digit_pincodes_are_valid() { Assert.True(PincodeRules.IsValid("244901")); Assert.True(PincodeRules.IsValid("110001")); }
    [Fact] public void Wrong_length_letters_or_leading_zero_are_invalid()
    {
        foreach (var p in new[] { "24490", "2449011", "24490A", "044901", "", "      " }) Assert.False(PincodeRules.IsValid(p));
        Assert.False(PincodeRules.IsValid(null));
    }
    [Fact] public void Spaces_are_removed_when_normalising() { Assert.Equal("244901", PincodeRules.Normalize(" 244 901 ")); Assert.Null(PincodeRules.Normalize("12 34")); }
    [Fact] public void A_pasted_list_is_split_and_checked()
    {
        var (valid, invalid) = PincodeRules.ParseList("244901, 244902\n110001;244901  abc 12345");
        Assert.Equal(3, valid.Count);                  // 244901 appears twice but is listed once
        Assert.Equal("244901", valid[0]);
        Assert.Equal(2, invalid.Count);
        Assert.Contains("abc", invalid); Assert.Contains("12345", invalid);
    }
    [Fact] public void An_empty_paste_gives_nothing() { var (v, i) = PincodeRules.ParseList(" \n "); Assert.Empty(v); Assert.Empty(i); }
}

public class PickupSlotsTests
{
    // 2026-06-01 06:00 UTC = 11:30 AM India time
    private static readonly DateTime MorningIst = new(2026, 6, 1, 6, 0, 0, DateTimeKind.Utc);
    private static PickupSettingsView Settings(bool enabled = true, bool sameDay = true, int cutoff = 15, bool nextDay = true,
        string slots = "10:00-13:00|13:00-16:00|16:00-19:00", int minHours = 2) => new(enabled, sameDay, cutoff, nextDay, slots, minHours);

    [Fact] public void India_time_is_utc_plus_five_thirty() => Assert.Equal(new DateTime(2026, 6, 1, 11, 30, 0), PickupSlots.ToIst(MorningIst));

    [Fact] public void Slots_are_parsed_with_readable_labels()
    {
        Assert.True(PickupSlots.TryParse("10:00-13:00|16:00-19:00", out var slots, out _));
        Assert.Equal(2, slots.Count);
        Assert.Equal("10:00 AM - 1:00 PM", slots[0].Label);
        Assert.Equal("4:00 PM - 7:00 PM", slots[1].Label);
        Assert.Equal("12:00 PM - 1:00 PM", PickupSlots.FormatLabel(12 * 60, 13 * 60));
        Assert.Equal("12:30 AM", PickupSlots.FormatTime(30));
    }

    [Fact] public void Bad_slot_text_is_refused()
    {
        foreach (var bad in new[] { "", "10-13", "13:00-10:00", "10:00-10:00", "25:00-26:00", "10:00-13:00|10:00-13:00", "10:75-12:00", "a:b-c:d" })
            Assert.False(PickupSlots.TryParse(bad, out _, out _));
    }

    [Fact] public void Today_only_offers_slots_that_start_after_the_minimum_notice()
    {
        // now = 11:30, needs 2 hours -> earliest start 13:30 -> only the 16:00 slot is left today
        var days = PickupSlots.Options(MorningIst, Settings());
        Assert.Equal(2, days.Count);
        Assert.Equal("Today", days[0].Label);
        Assert.Equal(new[] { "16:00-19:00" }, days[0].Slots.Select(s => s.Id).ToArray());
        Assert.Equal("Tomorrow", days[1].Label);
        Assert.Equal(3, days[1].Slots.Count);
        Assert.Equal(new DateOnly(2026, 6, 2), days[1].Date);
    }

    [Fact] public void Same_day_closes_after_the_cut_off_hour()
    {
        var afterCutoff = new DateTime(2026, 6, 1, 10, 0, 0, DateTimeKind.Utc);        // 15:30 India time
        var days = PickupSlots.Options(afterCutoff, Settings(cutoff: 15));
        Assert.Equal(1, days.Count);
        Assert.Equal("Tomorrow", days[0].Label);
    }

    [Fact] public void Today_disappears_when_no_slot_is_left()
    {
        var lateMorning = new DateTime(2026, 6, 1, 9, 0, 0, DateTimeKind.Utc);          // 14:30 IST, before a 16:00 cut-off but < 2h before 16:00
        var days = PickupSlots.Options(lateMorning, Settings(cutoff: 16));
        Assert.Equal(1, days.Count);
    }

    [Fact] public void Next_day_can_be_switched_off_and_pickup_can_be_closed()
    {
        Assert.Equal(1, PickupSlots.Options(MorningIst, Settings(nextDay: false)).Count);
        Assert.Empty(PickupSlots.Options(MorningIst, Settings(enabled: false)));
        Assert.Empty(PickupSlots.Options(MorningIst, Settings(slots: "garbage")));
    }

    [Fact] public void The_india_date_is_used_not_the_utc_date()
    {
        var lateUtc = new DateTime(2026, 6, 1, 20, 0, 0, DateTimeKind.Utc);            // 01:30 on June 2 in India
        var days = PickupSlots.Options(lateUtc, Settings(sameDay: false));
        Assert.Equal(new DateOnly(2026, 6, 3), days[0].Date);                          // "tomorrow" in India is June 3
    }

    [Fact] public void A_chosen_date_and_slot_must_be_on_offer()
    {
        var days = PickupSlots.Options(MorningIst, Settings());
        Assert.NotNull(PickupSlots.Find(days, new DateOnly(2026, 6, 2), "10:00-13:00"));
        Assert.Null(PickupSlots.Find(days, new DateOnly(2026, 6, 1), "10:00-13:00"));      // already too late today
        Assert.Null(PickupSlots.Find(days, new DateOnly(2026, 6, 5), "10:00-13:00"));
        Assert.Null(PickupSlots.Find(days, new DateOnly(2026, 6, 2), "09:00-10:00"));
    }

    [Fact] public void Settings_are_validated()
    {
        Assert.Empty(PickupSlots.ValidateSettings(Settings()));
        Assert.Equal(1, PickupSlots.ValidateSettings(Settings(cutoff: 30)).Count);
        Assert.Equal(1, PickupSlots.ValidateSettings(Settings(minHours: 50)).Count);
        Assert.Equal(1, PickupSlots.ValidateSettings(Settings(slots: "bad")).Count);
        Assert.Equal(1, PickupSlots.ValidateSettings(Settings(sameDay: false, nextDay: false)).Count);
        Assert.Empty(PickupSlots.ValidateSettings(Settings(enabled: false, sameDay: false, nextDay: false)));
    }
}

public class PickupRulesTests
{
    private static readonly DateOnly Today = new(2026, 6, 1);
    private static readonly List<PickupSlot> Slots = new() { new("10:00-13:00", "x", 600, 780) };
    private static List<string> Check(PickupStatus from, PickupStatus to, DateOnly? date = null, string? slot = null, string? note = null) =>
        PickupRules.ValidateUpdate(from, to, date, slot, note, Today, Slots);

    [Fact] public void Address_needs_enough_detail() { Assert.Equal(1, PickupRules.ValidateAddress("Flat 3", null).Count); Assert.Empty(PickupRules.ValidateAddress("Flat 3, Green Park, Rampur", "Near the temple")); Assert.Equal(1, PickupRules.ValidateAddress(new string('x', 301), null).Count); }
    [Fact] public void Normal_flow_is_allowed() { Assert.True(PickupRules.CanMove(PickupStatus.Requested, PickupStatus.Confirmed)); Assert.True(PickupRules.CanMove(PickupStatus.Confirmed, PickupStatus.Completed)); }
    [Fact] public void A_confirmed_pickup_can_be_rescheduled() => Assert.True(PickupRules.CanMove(PickupStatus.Confirmed, PickupStatus.Confirmed));
    [Fact] public void Final_statuses_cannot_change() { foreach (var to in Enum.GetValues<PickupStatus>()) { Assert.False(PickupRules.CanMove(PickupStatus.Completed, to)); Assert.False(PickupRules.CanMove(PickupStatus.Cancelled, to)); } }
    [Fact] public void A_pickup_cannot_be_completed_before_it_is_confirmed() => Assert.False(PickupRules.CanMove(PickupStatus.Requested, PickupStatus.Completed));
    [Fact] public void Confirming_needs_a_future_date_and_a_valid_slot()
    {
        Assert.Empty(Check(PickupStatus.Requested, PickupStatus.Confirmed, Today, "10:00-13:00"));
        Assert.Equal(1, Check(PickupStatus.Requested, PickupStatus.Confirmed, null, "10:00-13:00").Count);
        Assert.Equal(1, Check(PickupStatus.Requested, PickupStatus.Confirmed, Today.AddDays(-1), "10:00-13:00").Count);
        Assert.Equal(1, Check(PickupStatus.Requested, PickupStatus.Confirmed, Today.AddDays(30), "10:00-13:00").Count);
        Assert.Equal(1, Check(PickupStatus.Requested, PickupStatus.Confirmed, Today, "07:00-08:00").Count);
    }
    [Fact] public void Cancelling_needs_a_reason() { Assert.Equal(1, Check(PickupStatus.Requested, PickupStatus.Cancelled).Count); Assert.Empty(Check(PickupStatus.Requested, PickupStatus.Cancelled, note: "Customer unreachable")); }
    [Fact] public void Completing_needs_no_extra_details() => Assert.Empty(Check(PickupStatus.Confirmed, PickupStatus.Completed));
}
