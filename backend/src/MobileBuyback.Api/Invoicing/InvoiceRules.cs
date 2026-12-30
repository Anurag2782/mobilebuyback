using MobileBuyback.Api.Domain.Enums;

namespace MobileBuyback.Api.Invoicing;

public static class InvoiceRules
{
    private static readonly TimeSpan Ist = TimeSpan.FromHours(5.5);

    /// <summary>Indian financial year (April-March) of a UTC moment, in India time. 2027-02-10 gives "2026-27".</summary>
    public static string FinancialYear(DateTime utc)
    {
        var local = utc + Ist;
        var start = local.Month >= 4 ? local.Year : local.Year - 1;
        return $"{start}-{(start + 1) % 100:D2}";
    }

    public static string Number(string financialYear, int sequence) => $"MB/{financialYear}/{sequence:D5}";

    /// <summary>A bill exists only for a finished purchase that was paid in full, and only once.</summary>
    public static List<string> CanIssue(RequestStatus status, decimal? finalOffer, decimal totalPaid, bool alreadyIssued)
    {
        var errors = new List<string>();
        if (alreadyIssued) errors.Add("A bill has already been issued for this request.");
        if (status != RequestStatus.Completed) errors.Add("A bill can only be issued after the purchase is Completed.");
        else if (finalOffer is null or <= 0 || totalPaid != finalOffer) errors.Add("The payments recorded must equal the final offer before a bill can be issued.");
        return errors;
    }

    public const string Declaration =
        "I confirm that I am the lawful owner of the mobile phone described above, that it is free of any loan, lien or police/court case, " +
        "that I sold it to the store of my own free will for the amount stated, and that I have received the payment shown.";
}
