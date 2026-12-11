using MobileBuyback.Api.Domain.Enums;
using MobileBuyback.Api.Requests;
using Xunit;
using S = MobileBuyback.Api.Domain.Enums.RequestStatus;

namespace MobileBuyback.Tests.Requests;

public class TrackingTimelineTests
{
    private static string States(TrackingView v) => string.Join(",", v.Steps.Select(s => $"{s.Key}:{s.State}"));

    [Fact] public void A_new_shop_visit_request_waits_for_inspection() =>
        Assert.Equal("received:done,inspection:current,offer:upcoming,payment:upcoming", States(TrackingTimeline.Build(S.New, null, null, null)));

    [Fact] public void A_new_pickup_request_waits_for_the_pickup() =>
        Assert.Equal("received:done,pickup:current,inspection:upcoming,offer:upcoming,payment:upcoming", States(TrackingTimeline.Build(S.New, PickupStatus.Requested, null, null)));

    [Fact] public void A_confirmed_pickup_shows_the_date_and_still_waits()
    {
        var v = TrackingTimeline.Build(S.UnderReview, PickupStatus.Confirmed, null, "02 Jun, 10:00 AM - 1:00 PM");
        Assert.Contains("pickup:current", States(v));
        Assert.Contains("02 Jun, 10:00 AM - 1:00 PM", v.Steps.First(s => s.Key == "pickup").Description);
    }

    [Fact] public void After_the_phone_is_collected_inspection_is_next() =>
        Assert.Equal("received:done,pickup:done,inspection:current,offer:upcoming,payment:upcoming", States(TrackingTimeline.Build(S.UnderReview, PickupStatus.Completed, null, null)));

    [Fact] public void A_final_offer_is_shown_to_the_customer()
    {
        var v = TrackingTimeline.Build(S.OfferMade, null, 15000m, null);
        Assert.Equal("received:done,inspection:done,offer:current,payment:upcoming", States(v));
        Assert.Contains("₹15000", v.StatusMessage);
    }

    [Fact] public void Accepted_then_completed_moves_to_the_end()
    {
        Assert.Equal("received:done,inspection:done,offer:done,payment:current", States(TrackingTimeline.Build(S.Accepted, null, 100m, null)));
        Assert.Equal("received:done,inspection:done,offer:done,payment:done", States(TrackingTimeline.Build(S.Completed, null, 100m, null)));
    }

    [Fact] public void Exactly_one_step_is_current_for_every_open_status()
    {
        foreach (var st in new[] { S.New, S.UnderReview, S.OfferMade, S.Accepted })
            foreach (PickupStatus? pk in new PickupStatus?[] { null, PickupStatus.Requested, PickupStatus.Confirmed, PickupStatus.Completed })
                Assert.Equal(1, TrackingTimeline.Build(st, pk, 100m, "x").Steps.Count(s => s.State == "current"));
    }

    [Fact] public void Rejected_and_cancelled_requests_stop_the_timeline()
    {
        Assert.DoesNotContain("current", States(TrackingTimeline.Build(S.Rejected, null, null, null)));
        Assert.Contains("stopped", States(TrackingTimeline.Build(S.Cancelled, PickupStatus.Requested, null, null)));
        Assert.Equal("Request closed", TrackingTimeline.Build(S.Rejected, null, null, null).StatusTitle);
    }

    [Fact] public void A_cancelled_pickup_is_flagged() =>
        Assert.Contains("pickup:stopped", States(TrackingTimeline.Build(S.New, PickupStatus.Cancelled, null, null)));
}
