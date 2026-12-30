using System.Globalization;
using MobileBuyback.Api.Domain.Enums;

namespace MobileBuyback.Api.Requests;

public record TrackingStep(string Key, string Title, string Description, string State);   // State: done | current | upcoming | stopped
public record TrackingView(string StatusTitle, string StatusMessage, IReadOnlyList<TrackingStep> Steps);

/// <summary>
/// Turns a request's status (and optional pickup) into the customer-friendly progress shown on the tracking page.
/// Pure logic. Only information that is safe for the customer is produced (no internal notes).
/// </summary>
public static class TrackingTimeline
{
    public static TrackingView Build(RequestStatus status, PickupStatus? pickup, decimal? finalOffer, string? pickupWhen)
    {
        var closed = status is RequestStatus.Rejected or RequestStatus.Cancelled;
        var hasPickup = pickup is not null;
        var offerStage = status is RequestStatus.OfferMade or RequestStatus.Accepted or RequestStatus.Completed;
        var accepted = status is RequestStatus.Accepted or RequestStatus.Completed;
        var completed = status == RequestStatus.Completed;
        var pickupDone = pickup == PickupStatus.Completed || offerStage;
        var pickupStopped = pickup == PickupStatus.Cancelled && !offerStage;
        var inspectionDone = offerStage;
        var inspectionCurrent = !closed && !offerStage && (!hasPickup || pickup == PickupStatus.Completed);
        var offerText = finalOffer is { } f ? "₹" + f.ToString("0.##", CultureInfo.InvariantCulture) : "";

        string State(bool done, bool current, bool stopped = false) =>
            done ? "done" : stopped ? "stopped" : closed ? "stopped" : current ? "current" : "upcoming";

        var steps = new List<TrackingStep> { new("received", "Request received", "The store has your request and your estimate.", "done") };

        if (hasPickup)
        {
            var desc = pickup switch
            {
                PickupStatus.Confirmed when !pickupDone => $"Pickup confirmed for {pickupWhen}. Please keep your phone, its charger and a valid ID ready.",
                PickupStatus.Completed => "The store has collected your phone.",
                PickupStatus.Cancelled when !offerStage => "This pickup was cancelled. Please contact the store.",
                _ when pickupDone => "Your phone has reached the store.",
                _ => "The store will call you to confirm the pickup date and time.",
            };
            steps.Add(new("pickup", "Home pickup", desc, State(pickupDone, !pickupDone && !pickupStopped, pickupStopped)));
        }

        steps.Add(new("inspection", "Phone inspection",
            hasPickup ? "The store inspects your phone and prepares the final offer." : "Visit the store with your phone, its charger and a valid ID. The store will inspect it.",
            State(inspectionDone, inspectionCurrent)));
        steps.Add(new("offer", "Final offer",
            status == RequestStatus.OfferMade ? $"Your final offer is {offerText}. Please contact the store to accept it." :
            accepted ? $"You accepted the final offer{(offerText.Length > 0 ? " of " + offerText : "")}." : "After inspection the store makes you a final offer. You can accept or refuse it.",
            State(accepted, status == RequestStatus.OfferMade)));
        steps.Add(new("payment", "Payment",
            completed ? "Payment complete. Thank you!" : status == RequestStatus.Accepted ? "The store will pay you and complete the purchase." : "You are paid after you accept the final offer.",
            State(completed, status == RequestStatus.Accepted)));

        var (title, message) = status switch
        {
            RequestStatus.New => ("Request received", hasPickup ? "The store will call you soon to confirm your pickup." : "Please visit the store with your phone for inspection."),
            RequestStatus.UnderReview => ("Under review", "The store is reviewing your request."),
            RequestStatus.OfferMade => ("Your final offer is ready", $"The store's final offer is {offerText}. You can accept or refuse it."),
            RequestStatus.Accepted => ("Offer accepted", "The store will complete the payment."),
            RequestStatus.Completed => ("Completed", "Your phone has been purchased and payment is recorded. Thank you!"),
            RequestStatus.Rejected => ("Request closed", "The store could not complete this request. Please contact the store for details."),
            _ => ("Request cancelled", "This request was cancelled."),
        };
        return new TrackingView(title, message, steps);
    }
}
