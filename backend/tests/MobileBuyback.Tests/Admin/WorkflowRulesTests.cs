using MobileBuyback.Api.Admin;
using MobileBuyback.Api.Domain.Enums;
using Xunit;
using S = MobileBuyback.Api.Domain.Enums.RequestStatus;

namespace MobileBuyback.Tests.Admin;

public class StatusTransitionTests
{
    [Fact] public void Normal_happy_path_is_allowed()
    {
        Assert.True(StatusTransitions.CanMove(S.New, S.UnderReview));
        Assert.True(StatusTransitions.CanMove(S.UnderReview, S.OfferMade));
        Assert.True(StatusTransitions.CanMove(S.OfferMade, S.Accepted));
        Assert.True(StatusTransitions.CanMove(S.Accepted, S.Completed));
    }

    [Fact] public void Steps_cannot_be_skipped()
    {
        Assert.False(StatusTransitions.CanMove(S.New, S.Accepted));
        Assert.False(StatusTransitions.CanMove(S.New, S.Completed));
        Assert.False(StatusTransitions.CanMove(S.UnderReview, S.Accepted));
        Assert.False(StatusTransitions.CanMove(S.OfferMade, S.Completed));
    }

    [Fact] public void Final_statuses_have_no_way_out()
    {
        foreach (var s in new[] { S.Completed, S.Rejected, S.Cancelled })
            Assert.Empty(StatusTransitions.Next(s));
    }

    [Fact] public void Every_open_status_can_be_cancelled_or_rejected_where_it_makes_sense()
    {
        Assert.True(StatusTransitions.CanMove(S.New, S.Rejected));
        Assert.True(StatusTransitions.CanMove(S.OfferMade, S.Rejected));
        Assert.True(StatusTransitions.CanMove(S.Accepted, S.Cancelled));
        Assert.False(StatusTransitions.CanMove(S.Accepted, S.Rejected));
    }

    [Fact] public void Offer_made_is_never_offered_in_the_status_form()
    {
        Assert.False(StatusTransitions.ManuallySettable(S.UnderReview).Contains(S.OfferMade));
        Assert.True(StatusTransitions.ManuallySettable(S.OfferMade).Contains(S.UnderReview));
    }

    [Fact] public void A_revised_offer_can_go_back_to_review() => Assert.True(StatusTransitions.CanMove(S.OfferMade, S.UnderReview));
}

public class StatusChangeRulesTests
{
    [Fact] public void Valid_change_has_no_errors() => Assert.Empty(StatusChangeRules.Validate(S.New, S.UnderReview, null, null, 0));
    [Fact] public void Invalid_jump_is_refused() => Assert.Equal(1, StatusChangeRules.Validate(S.New, S.Completed, null, null, 0).Count);
    [Fact] public void Offer_made_cannot_be_set_directly() => Assert.Equal(1, StatusChangeRules.Validate(S.UnderReview, S.OfferMade, null, 5000m, 0).Count);
    [Fact] public void Rejecting_needs_a_reason() { Assert.Equal(1, StatusChangeRules.Validate(S.New, S.Rejected, " ", null, 0).Count); Assert.Empty(StatusChangeRules.Validate(S.New, S.Rejected, "Stolen phone", null, 0)); }
    [Fact] public void Cancelling_needs_a_reason() => Assert.Equal(1, StatusChangeRules.Validate(S.Accepted, S.Cancelled, null, 5000m, 0).Count);
    [Fact] public void Cannot_cancel_after_money_was_paid() => Assert.True(StatusChangeRules.Validate(S.Accepted, S.Cancelled, "changed mind", 5000m, 1000m).Count >= 1);
    [Fact] public void Accepting_requires_a_saved_offer() => Assert.Equal(1, StatusChangeRules.Validate(S.OfferMade, S.Accepted, null, null, 0).Count);
    [Fact] public void Accepting_with_an_offer_is_fine() => Assert.Empty(StatusChangeRules.Validate(S.OfferMade, S.Accepted, null, 5000m, 0));

    [Fact] public void Completing_requires_payments_equal_to_the_offer()
    {
        Assert.Equal(1, StatusChangeRules.Validate(S.Accepted, S.Completed, null, 5000m, 0).Count);
        Assert.Equal(1, StatusChangeRules.Validate(S.Accepted, S.Completed, null, 5000m, 4000m).Count);
        Assert.Empty(StatusChangeRules.Validate(S.Accepted, S.Completed, null, 5000m, 5000m));
    }
}

public class OfferRulesTests
{
    [Fact] public void Offer_equal_to_estimate_needs_no_reason() => Assert.Empty(OfferRules.Validate(16160m, 16160m, null));
    [Fact] public void After_inspection_the_message_names_the_inspected_value_not_the_estimate()
    {
        Assert.Contains("inspected value", OfferRules.Validate(15000m, 14200m, null, "inspected value")[0]);
        Assert.Contains("estimate", OfferRules.Validate(15000m, 14200m, null)[0]);
    }
    [Fact] public void An_offer_equal_to_the_inspected_value_needs_no_reason() => Assert.Empty(OfferRules.Validate(14200m, 14200m, null, "inspected value"));
    [Fact] public void Different_offer_needs_a_reason() => Assert.Equal(1, OfferRules.Validate(15000m, 16160m, "  ").Count);
    [Fact] public void Different_offer_with_reason_is_fine() => Assert.Empty(OfferRules.Validate(15000m, 16160m, "Battery weaker than described"));
    [Fact] public void Higher_offer_also_needs_a_reason() => Assert.Equal(1, OfferRules.Validate(17000m, 16160m, null).Count);
    [Fact] public void Zero_and_negative_offers_are_refused() { Assert.True(OfferRules.Validate(0m, 0m, null).Count >= 1); Assert.True(OfferRules.Validate(-5m, 100m, "x").Count >= 1); }
    [Fact] public void More_than_two_decimals_is_refused() => Assert.True(OfferRules.Validate(100.123m, 100.123m, null).Count >= 1);
    [Fact] public void Absurdly_large_offers_are_refused() => Assert.True(OfferRules.Validate(OfferRules.MaxAmount + 1, 1m, "x").Count >= 1);
    [Fact] public void Only_open_requests_can_get_an_offer()
    {
        Assert.True(OfferRules.StatusAllows(S.New));
        Assert.True(OfferRules.StatusAllows(S.UnderReview));
        Assert.True(OfferRules.StatusAllows(S.OfferMade));
        Assert.False(OfferRules.StatusAllows(S.Accepted));
        Assert.False(OfferRules.StatusAllows(S.Completed));
    }
}

public class PaymentRulesTests
{
    private static readonly DateTime Now = new(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc);
    private static List<string> Check(decimal amount, PaymentMethod m = PaymentMethod.Cash, string? reference = null, DateTime? paidAt = null, decimal? offer = 10000m, decimal paid = 0m) =>
        PaymentRules.Validate(amount, m, reference, paidAt ?? Now, Now, offer, paid);

    [Fact] public void Cash_payment_for_part_of_the_offer_is_fine() => Assert.Empty(Check(4000m));
    [Fact] public void Full_remaining_amount_is_fine() => Assert.Empty(Check(6000m, paid: 4000m));
    [Fact] public void Overpaying_is_refused() => Assert.Equal(1, Check(6000.01m, paid: 4000m).Count);
    [Fact] public void Zero_amount_is_refused() => Assert.True(Check(0m).Count >= 1);
    [Fact] public void Upi_and_bank_transfer_need_a_reference()
    {
        Assert.Equal(1, Check(1000m, PaymentMethod.Upi).Count);
        Assert.Equal(1, Check(1000m, PaymentMethod.BankTransfer, " ").Count);
        Assert.Empty(Check(1000m, PaymentMethod.Upi, "UPI123456"));
    }
    [Fact] public void Cash_does_not_need_a_reference() => Assert.Empty(Check(1000m, PaymentMethod.Cash, null));
    [Fact] public void Future_payment_dates_are_refused() => Assert.Equal(1, Check(1000m, paidAt: Now.AddHours(2)).Count);
    [Fact] public void Small_clock_differences_are_tolerated() => Assert.Empty(Check(1000m, paidAt: Now.AddMinutes(3)));
    [Fact] public void No_offer_means_no_payment() => Assert.Equal(1, Check(1000m, offer: null).Count);
    [Fact] public void Only_accepted_requests_take_payments() { Assert.True(PaymentRules.StatusAllows(S.Accepted)); Assert.False(PaymentRules.StatusAllows(S.OfferMade)); Assert.False(PaymentRules.StatusAllows(S.Completed)); }

    [Fact] public void Payment_times_are_normalised_to_utc()
    {
        Assert.Equal(Now, PaymentRules.NormalizePaidAt(null, Now));
        var unspecified = new DateTime(2026, 6, 1, 9, 30, 0, DateTimeKind.Unspecified);
        Assert.Equal(DateTimeKind.Utc, PaymentRules.NormalizePaidAt(unspecified, Now).Kind);
        Assert.Equal(unspecified.Ticks, PaymentRules.NormalizePaidAt(unspecified, Now).Ticks);
    }
}

public class ReopenRulesTests
{
    private static readonly DateTime Now = new(2026, 12, 13, 12, 0, 0, DateTimeKind.Utc);
    [Fact] public void The_owner_can_reopen_a_rejected_request_at_any_time() => Assert.Empty(ReopenRules.Validate(RequestStatus.Rejected, Now.AddDays(-40), Now, true, 24, "Customer changed their mind"));
    [Fact] public void An_agent_can_reopen_inside_the_window() => Assert.Empty(ReopenRules.Validate(RequestStatus.Rejected, Now.AddHours(-3), Now, false, 24, "Tapped no by mistake"));
    [Fact] public void An_agent_cannot_reopen_after_the_window() => Assert.Single(ReopenRules.Validate(RequestStatus.Rejected, Now.AddHours(-25), Now, false, 24, "Tapped no by mistake"));
    [Fact] public void An_agent_cannot_reopen_when_the_owner_switched_it_off() => Assert.Single(ReopenRules.Validate(RequestStatus.Rejected, Now.AddMinutes(-5), Now, false, 0, "Tapped no by mistake"));
    [Fact] public void A_reason_is_always_needed() { Assert.Single(ReopenRules.Validate(RequestStatus.Rejected, Now, Now, true, 24, " ")); Assert.Single(ReopenRules.Validate(RequestStatus.Rejected, Now, Now, true, 24, "ab")); }
    [Theory]
    [InlineData(RequestStatus.New)] [InlineData(RequestStatus.UnderReview)] [InlineData(RequestStatus.OfferMade)] [InlineData(RequestStatus.Accepted)]
    [InlineData(RequestStatus.Completed)] [InlineData(RequestStatus.Cancelled)]
    public void Only_a_rejected_request_can_be_reopened(RequestStatus s) => Assert.Single(ReopenRules.Validate(s, Now, Now, true, 24, "reason"));
    [Fact] public void The_deadline_is_the_rejection_time_plus_the_hours_and_empty_when_switched_off()
    {
        Assert.Equal(Now.AddHours(24), ReopenRules.Deadline(Now, 24)!.Value);
        Assert.Null(ReopenRules.Deadline(Now, 0));
        Assert.Null(ReopenRules.Deadline(null, 24));
    }
}
