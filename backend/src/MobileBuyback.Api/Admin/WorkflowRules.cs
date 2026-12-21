using System.Globalization;
using MobileBuyback.Api.Domain.Enums;

namespace MobileBuyback.Api.Admin;

/// <summary>
/// Which status changes are allowed. Anything not listed is refused.
///   New -> UnderReview | Rejected | Cancelled
///   UnderReview -> OfferMade | Rejected | Cancelled
///   OfferMade -> UnderReview (revise) | Accepted | Rejected (customer said no) | Cancelled
///   Accepted -> Completed | Cancelled
///   Completed / Rejected / Cancelled are final.
/// </summary>
public static class StatusTransitions
{
    private static readonly Dictionary<RequestStatus, RequestStatus[]> Map = new()
    {
        [RequestStatus.New] = new[] { RequestStatus.UnderReview, RequestStatus.Rejected, RequestStatus.Cancelled },
        [RequestStatus.UnderReview] = new[] { RequestStatus.OfferMade, RequestStatus.Rejected, RequestStatus.Cancelled },
        [RequestStatus.OfferMade] = new[] { RequestStatus.UnderReview, RequestStatus.Accepted, RequestStatus.Rejected, RequestStatus.Cancelled },
        [RequestStatus.Accepted] = new[] { RequestStatus.Completed, RequestStatus.Cancelled },
        [RequestStatus.Completed] = Array.Empty<RequestStatus>(),
        [RequestStatus.Rejected] = Array.Empty<RequestStatus>(),
        [RequestStatus.Cancelled] = Array.Empty<RequestStatus>(),
    };

    public static IReadOnlyList<RequestStatus> Next(RequestStatus from) => Map[from];
    public static bool CanMove(RequestStatus from, RequestStatus to) => Map[from].Contains(to);

    /// <summary>What the admin may pick in the status form. "Offer made" is only set by saving a final offer.</summary>
    public static IReadOnlyList<RequestStatus> ManuallySettable(RequestStatus from) =>
        Map[from].Where(s => s != RequestStatus.OfferMade).ToList();
}

public static class StatusChangeRules
{
    public static List<string> Validate(RequestStatus from, RequestStatus to, string? note, decimal? finalOffer, decimal totalPaid)
    {
        var errors = new List<string>();
        if (!StatusTransitions.CanMove(from, to)) { errors.Add($"A request cannot move from {from} to {to}."); return errors; }
        if (to == RequestStatus.OfferMade) errors.Add("Save a final offer to move a request to Offer made.");
        if (to is RequestStatus.Rejected or RequestStatus.Cancelled && string.IsNullOrWhiteSpace(note)) errors.Add("Please write the reason.");
        if (to == RequestStatus.Accepted && finalOffer is null) errors.Add("A final offer must be saved before it can be accepted.");
        if (to == RequestStatus.Cancelled && totalPaid > 0) errors.Add("Payments are already recorded, so this request cannot be cancelled.");
        if (to == RequestStatus.Completed)
        {
            if (finalOffer is null) errors.Add("A final offer must be saved before completing.");
            else if (totalPaid != finalOffer) errors.Add(
                $"Payments recorded (Rs {totalPaid.ToString("0.##", CultureInfo.InvariantCulture)}) must equal the final offer (Rs {finalOffer.Value.ToString("0.##", CultureInfo.InvariantCulture)}) before completing.");
        }
        return errors;
    }
}

public static class OfferRules
{
    public const decimal MaxAmount = 10_000_000m;

    public static bool StatusAllows(RequestStatus s) => s is RequestStatus.New or RequestStatus.UnderReview or RequestStatus.OfferMade;

    /// <summary>A reason is mandatory whenever the offer differs from the yardstick: the inspected value if the phone was inspected, otherwise the estimate the customer was shown.</summary>
    /// <param name="basis">What the offer is compared with in the message: the online "estimate", or the "inspected value" once the phone was checked.</param>
    public static List<string> Validate(decimal amount, decimal estimate, string? reason, string basis = "estimate")
    {
        var errors = new List<string>();
        if (amount <= 0) errors.Add("The offer must be more than zero. To decline the phone, set the status to Rejected instead.");
        else if (amount > MaxAmount) errors.Add("The offer is too large.");
        if (decimal.Round(amount, 2) != amount) errors.Add("The offer can have at most 2 decimal places.");
        if (amount != estimate && string.IsNullOrWhiteSpace(reason)) errors.Add($"Please explain why the offer is different from the {basis}.");
        if (reason is { Length: > 1000 }) errors.Add("The reason is too long (maximum 1000 characters).");
        return errors;
    }
}

public static class PaymentRules
{
    public static bool StatusAllows(RequestStatus s) => s == RequestStatus.Accepted;

    public static List<string> Validate(decimal amount, PaymentMethod method, string? reference, DateTime paidAtUtc,
        DateTime nowUtc, decimal? finalOffer, decimal alreadyPaid)
    {
        var errors = new List<string>();
        if (finalOffer is null) { errors.Add("There is no final offer to pay against."); return errors; }
        if (amount <= 0) errors.Add("The payment amount must be more than zero.");
        if (decimal.Round(amount, 2) != amount) errors.Add("The amount can have at most 2 decimal places.");
        if (alreadyPaid + amount > finalOffer)
            errors.Add($"This would pay more than the final offer. Remaining to pay: Rs {(finalOffer.Value - alreadyPaid).ToString("0.##", CultureInfo.InvariantCulture)}.");
        if (method is PaymentMethod.Upi or PaymentMethod.BankTransfer && string.IsNullOrWhiteSpace(reference))
            errors.Add("Enter the UPI or bank reference number.");
        if (reference is { Length: > 100 }) errors.Add("The payment reference is too long.");
        if (paidAtUtc > nowUtc.AddMinutes(5)) errors.Add("The payment date cannot be in the future.");
        return errors;
    }

    /// <summary>Always store payment times as UTC.</summary>
    public static DateTime NormalizePaidAt(DateTime? value, DateTime nowUtc) => value switch
    {
        null => nowUtc,
        { Kind: DateTimeKind.Utc } v => v,
        { Kind: DateTimeKind.Local } v => v.ToUniversalTime(),
        var v => DateTime.SpecifyKind(v!.Value, DateTimeKind.Utc),
    };
}

/// <summary>Reopening an offer that was rejected by mistake.</summary>
public static class ReopenRules
{
    public static DateTime? Deadline(DateTime? rejectedAtUtc, int agentHours) =>
        rejectedAtUtc is { } t && agentHours > 0 ? t.AddHours(agentHours) : null;

    /// <summary>The owner may reopen a rejected request at any time. An agent only within the hours the owner allows (0 = never).</summary>
    public static List<string> Validate(RequestStatus status, DateTime? rejectedAtUtc, DateTime nowUtc, bool isOwner, int agentHours, string? reason)
    {
        var errors = new List<string>();
        if (status != RequestStatus.Rejected) { errors.Add("Only a rejected request can be reopened."); return errors; }
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length < 3) errors.Add("Write a short reason for reopening.");
        if (!isOwner)
        {
            if (agentHours <= 0) errors.Add("The owner has not allowed agents to reopen a rejected offer. Please call the owner.");
            else if (Deadline(rejectedAtUtc, agentHours) is { } d && nowUtc > d) errors.Add($"The time to reopen has passed ({agentHours} hours after the customer said no). Please call the owner.");
        }
        return errors;
    }
}
