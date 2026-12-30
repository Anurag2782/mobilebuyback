using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MobileBuyback.Api.Common;
using MobileBuyback.Api.Data;
using MobileBuyback.Api.Domain.Entities;
using MobileBuyback.Api.Domain.Enums;
using MobileBuyback.Api.Dtos;
using MobileBuyback.Api.Notifications;
using MobileBuyback.Api.Requests;

namespace MobileBuyback.Api.Quotes;

/// <summary>What must be true before money changes hands: ID proof, and (when the owner asks for it) one-time codes from the customer.</summary>
public class SaleCheckService(AppDbContext db, TimeProvider time, SmsSender sms, IEmailSender email,
    IOptions<EmailOptions> emailOptions, IOptions<ShopOptions> shop)
{
    private static readonly TimeSpan Life = TimeSpan.FromMinutes(10);

    private static ApiException Refused(string field, string message) =>
        new(409, "Action not allowed", message, new Dictionary<string, string[]> { [field] = new[] { message } });

    public static InspectionRequirementsDto PhoneOnly(InspectionRequirementsDto r) =>
        r with { IdTypeRequired = false, IdNumberRequired = false, IdPhotoRequired = false };

    private Task<bool> RequiredAsync(CancellationToken ct) =>
        db.SiteSettings.AsNoTracking().OrderBy(s => s.Id).Select(s => s.RequireOtp).FirstOrDefaultAsync(ct);

    public async Task<OtpSettingDto> SettingAsync(CancellationToken ct) =>
        new(await RequiredAsync(ct), sms.IsConfigured ? "SMS" : emailOptions.Value.IsConfigured ? "Email" : "None");

    public async Task<OtpSettingDto> SaveSettingAsync(bool required, CancellationToken ct)
    {
        if (required && !sms.IsConfigured && !emailOptions.Value.IsConfigured)
            throw ApiException.Validation("otp", "Set up SMS or email on the server first, otherwise no code can be sent.");
        var s = await db.SiteSettings.OrderBy(x => x.Id).FirstOrDefaultAsync(ct);
        if (s is null) db.SiteSettings.Add(s = new SiteSettings());
        s.RequireOtp = required;
        await db.SaveChangesAsync(ct);
        return await SettingAsync(ct);
    }

    private async Task<List<string>> MissingIdAsync(BuybackRequest r, CancellationToken ct)
    {
        var s = await db.InspectionSettings.AsNoTracking().FirstOrDefaultAsync(ct) ?? new InspectionSettings();
        var photos = await db.InspectionPhotos.CountAsync(p => p.BuybackRequestId == r.Id && p.Kind == EvidenceKind.IdProof, ct);
        var rules = new InspectionRequirementsDto(false, 0, s.MaxPhonePhotos, s.RequireIdType, s.RequireIdNumber, s.RequireIdPhoto, s.MaxIdPhotos,
            IdProofRules.ParseTypes(s.IdTypes), s.AgentCanBuy, s.AgentMaxOffer, s.AgentReopenHours);
        return IdProofRules.MissingEvidence(rules, 0, photos, r.IdType, r.IdNumber);
    }

    public async Task EnsureIdAsync(BuybackRequest r, CancellationToken ct)
    {
        var missing = await MissingIdAsync(r, ct);
        if (missing.Count > 0) throw Refused("identity", "Take the seller's ID proof first. " + string.Join(" ", missing));
    }

    private Task<bool> PaymentVerifiedAsync(BuybackRequest r, CancellationToken ct) =>
        db.OtpChallenges.AnyAsync(c => c.BuybackRequestId == r.Id && c.Purpose == OtpPurpose.Payment && c.VerifiedAt != null && c.Amount == r.FinalOfferAmount, ct);

    private Task<bool> ArrivalVerifiedAsync(int requestId, int? agentId, CancellationToken ct) =>
        db.OtpChallenges.AnyAsync(c => c.BuybackRequestId == requestId && c.Purpose == OtpPurpose.Arrival && c.VerifiedAt != null
                                       && (agentId == null || c.SentByAdminId == agentId), ct);

    public async Task EnsurePaymentCodeAsync(BuybackRequest r, CancellationToken ct)
    {
        if (await RequiredAsync(ct) && !await PaymentVerifiedAsync(r, ct))
            throw Refused("otp", "Ask the customer for the payment code (OTP) first.");
    }

    public async Task EnsureArrivalAsync(int requestId, int agentId, CancellationToken ct)
    {
        if (await RequiredAsync(ct) && !await ArrivalVerifiedAsync(requestId, agentId, ct))
            throw Refused("otp", "Verify your arrival with the customer's code (OTP) first.");
    }

    private async Task<BuybackRequest> LoadAsync(int id, CancellationToken ct) =>
        await db.BuybackRequests.FirstOrDefaultAsync(r => r.Id == id, ct) ?? throw ApiException.NotFound("Request");

    public async Task<SaleChecksDto> GetAsync(int requestId, int? agentId, CancellationToken ct)
    {
        var r = await LoadAsync(requestId, ct);
        var missing = await MissingIdAsync(r, ct);
        return new SaleChecksDto(await RequiredAsync(ct), await ArrivalVerifiedAsync(requestId, agentId, ct),
            await PaymentVerifiedAsync(r, ct), missing.Count == 0, missing);
    }

    private static string Hash(int requestId, OtpPurpose purpose, string code) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{requestId}:{purpose}:{code}")));

    public async Task<OtpSentDto> SendAsync(int requestId, int adminId, OtpPurpose purpose, CancellationToken ct)
    {
        var r = await LoadAsync(requestId, ct);
        if (purpose == OtpPurpose.Payment)
        {
            if (r.Status != RequestStatus.Accepted) throw Refused("otp", "A payment code is sent after the customer accepts the price.");
            await EnsureIdAsync(r, ct);
        }
        else if (r.Status is RequestStatus.Completed or RequestStatus.Cancelled or RequestStatus.Rejected)
            throw Refused("otp", $"This request is {r.Status}.");

        var now = time.GetUtcNow().UtcDateTime;
        var since = now.AddHours(-1);
        var recent = await db.OtpChallenges.Where(c => c.BuybackRequestId == requestId && c.Purpose == purpose && c.CreatedAt >= since)
            .Select(c => c.CreatedAt).ToListAsync(ct);
        if (recent.Count >= 5 || recent.Any(t => t > now.AddSeconds(-30)))
            throw Refused("otp", "A code was sent very recently. Please wait before sending another.");

        var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        OtpSentDto sent;
        if (sms.IsConfigured)
        {
            if (!await sms.SendCodeAsync(r.CustomerMobile, code, ct)) throw Refused("otp", "The SMS could not be sent. Please try again.");
            sent = new OtpSentDto("SMS", "mobile ending " + r.CustomerMobile[^4..]);
        }
        else
        {
            if (string.IsNullOrWhiteSpace(r.CustomerEmail)) throw Refused("otp", "SMS is not set up and this customer gave no email address.");
            var what = purpose == OtpPurpose.Arrival ? "confirm that our pickup person has reached you"
                : $"confirm your payment of Rs {r.FinalOfferAmount:0.##}" + PayeeText(r);
            var result = await email.SendAsync(EmailTemplates.ActionCode(r.CustomerEmail, shop.Value.Name, code, what), ct);
            if (!result.Sent) throw Refused("otp", "The email could not be sent. " + result.Error);
            var at = r.CustomerEmail.IndexOf('@');
            sent = new OtpSentDto("Email", r.CustomerEmail[..1] + "***" + r.CustomerEmail[at..]);
        }
        db.OtpChallenges.Add(new OtpChallenge
        {
            BuybackRequestId = requestId, Purpose = purpose, CodeHash = Hash(requestId, purpose, code), ExpiresAt = now + Life,
            Amount = purpose == OtpPurpose.Payment ? r.FinalOfferAmount : null, SentByAdminId = adminId,
        });
        await db.SaveChangesAsync(ct);
        return sent;
    }

    private static string PayeeText(BuybackRequest r) => r.PayeeMethod switch
    {
        PaymentMethod.Upi => $" to the UPI ID {r.PayeeUpiId}",
        PaymentMethod.BankTransfer when r.PayeeAccount is { Length: >= 4 } a => $" to the bank account ending {a[^4..]}",
        _ => "",
    };

    public async Task VerifyAsync(int requestId, int adminId, OtpPurpose purpose, string? code, CancellationToken ct)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var row = await db.OtpChallenges.Where(c => c.BuybackRequestId == requestId && c.Purpose == purpose && c.SentByAdminId == adminId)
            .OrderByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id).FirstOrDefaultAsync(ct);
        if (row is null || row.VerifiedAt is not null || row.ExpiresAt < now || row.Attempts >= 5)
            throw Refused("otp", "Send a new code and try again.");
        if (row.CodeHash != Hash(requestId, purpose, (code ?? "").Trim()))
        {
            row.Attempts++;
            await db.SaveChangesAsync(ct);
            throw ApiException.Validation("otp", "That code is not correct.");
        }
        row.VerifiedAt = now;
        var r = await LoadAsync(requestId, ct);
        db.RequestStatusHistory.Add(new RequestStatusHistory
        {
            BuybackRequestId = requestId, FromStatus = r.Status, ToStatus = r.Status, ChangedByAdminId = adminId,
            Note = purpose == OtpPurpose.Arrival ? "Arrival confirmed with the customer's code" : $"Payment of Rs {row.Amount:0.##} confirmed with the customer's code",
        });
        await db.SaveChangesAsync(ct);
    }

    // ---------------- where the customer wants to be paid ----------------
    public async Task<PayeeDto> PayeeAsync(int requestId, CancellationToken ct)
    {
        var r = await db.BuybackRequests.AsNoTracking().Include(x => x.Payments).FirstOrDefaultAsync(x => x.Id == requestId, ct)
                ?? throw ApiException.NotFound("Request");
        var remaining = Math.Max(0, (r.FinalOfferAmount ?? 0) - r.Payments.Sum(p => p.Amount));
        var link = r.PayeeMethod == PaymentMethod.Upi && r.Status == RequestStatus.Accepted && remaining > 0
            ? PayeeRules.UpiLink(r.PayeeUpiId!, r.PayeeName!, remaining, r.Reference) : null;
        return new PayeeDto(r.PayeeMethod, r.PayeeName, r.PayeeUpiId, r.PayeeAccount, r.PayeeIfsc, remaining, link);
    }

    public async Task<PayeeDto> SavePayeeAsync(int requestId, int adminId, SavePayeeRequest body, CancellationToken ct)
    {
        var r = await LoadAsync(requestId, ct);
        if (r.Status != RequestStatus.Accepted) throw Refused("payee", "Payment details are taken after the customer accepts the price.");
        var name = (body.Name ?? "").Trim(); var upi = (body.UpiId ?? "").Trim();
        var account = (body.AccountNumber ?? "").Trim(); var ifsc = (body.Ifsc ?? "").Trim().ToUpperInvariant();
        var errors = PayeeRules.Validate(body.Method, name, upi, account, ifsc);
        if (errors.Count > 0) throw ApiException.Validation("payee", errors.ToArray());

        r.PayeeMethod = body.Method; r.PayeeName = name;
        r.PayeeUpiId = body.Method == PaymentMethod.Upi ? upi : null;
        r.PayeeAccount = body.Method == PaymentMethod.BankTransfer ? account : null;
        r.PayeeIfsc = body.Method == PaymentMethod.BankTransfer ? ifsc : null;
        // Changing where the money goes needs a fresh confirmation from the customer.
        db.OtpChallenges.RemoveRange(await db.OtpChallenges.Where(c => c.BuybackRequestId == requestId && c.Purpose == OtpPurpose.Payment).ToListAsync(ct));
        db.RequestStatusHistory.Add(new RequestStatusHistory
        {
            BuybackRequestId = requestId, FromStatus = r.Status, ToStatus = r.Status, ChangedByAdminId = adminId,
            Note = $"Payment details saved ({body.Method})",
        });
        await db.SaveChangesAsync(ct);
        return await PayeeAsync(requestId, ct);
    }
}

public static class PayeeRules
{
    public static List<string> Validate(PaymentMethod method, string name, string upi, string account, string ifsc)
    {
        var errors = new List<string>();
        if (method is not (PaymentMethod.Upi or PaymentMethod.BankTransfer)) { errors.Add("Choose UPI or bank transfer."); return errors; }
        if (name.Length is < 2 or > 100) errors.Add("Enter the account holder's name.");
        if (method == PaymentMethod.Upi && (upi.Length > 100 || !System.Text.RegularExpressions.Regex.IsMatch(upi, @"^[A-Za-z0-9._\-]{2,}@[A-Za-z][A-Za-z0-9.\-]+$")))
            errors.Add("A UPI ID looks like name@bank.");
        if (method == PaymentMethod.BankTransfer)
        {
            if (!System.Text.RegularExpressions.Regex.IsMatch(account, "^[0-9]{9,18}$")) errors.Add("The account number is 9 to 18 digits.");
            if (!System.Text.RegularExpressions.Regex.IsMatch(ifsc, "^[A-Z]{4}0[A-Z0-9]{6}$")) errors.Add("An IFSC code looks like SBIN0001234.");
        }
        return errors;
    }

    public static string UpiLink(string upi, string name, decimal amount, string note) =>
        $"upi://pay?pa={Uri.EscapeDataString(upi).Replace("%40", "@")}&pn={Uri.EscapeDataString(name)}&am={amount.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)}&cu=INR&tn={Uri.EscapeDataString(note)}";
}
