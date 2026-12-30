using Microsoft.EntityFrameworkCore;
using MobileBuyback.Api.Common;
using MobileBuyback.Api.Data;
using MobileBuyback.Api.Domain.Entities;
using MobileBuyback.Api.Domain.Enums;
using MobileBuyback.Api.Dtos;
using MobileBuyback.Api.Valuation;

namespace MobileBuyback.Api.Requests;

public static class ImeiRules
{
    /// <summary>15 digits with a valid check digit (the Luhn test every real IMEI passes).</summary>
    public static bool IsValid(string imei)
    {
        if (imei.Length != 15 || !imei.All(char.IsAsciiDigit)) return false;
        var sum = 0;
        for (var i = 0; i < 15; i++)
        {
            var d = imei[i] - '0';
            if (i % 2 == 1) { d *= 2; if (d > 9) d -= 9; }
            sum += d;
        }
        return sum % 10 == 0;
    }
}

public class RequestExtrasService(AppDbContext db, TimeProvider time)
{
    private DateTime Now => time.GetUtcNow().UtcDateTime;

    private async Task<BuybackRequest> LoadAsync(int id, CancellationToken ct) =>
        await db.BuybackRequests.Include(r => r.QuoteSnapshot).Include(r => r.PickupBooking).Include(r => r.Photos)
            .FirstOrDefaultAsync(r => r.Id == id, ct) ?? throw ApiException.NotFound("Request");

    private void Note(BuybackRequest r, int adminId, string note) => db.RequestStatusHistory.Add(new RequestStatusHistory
    {
        BuybackRequestId = r.Id, FromStatus = r.Status, ToStatus = r.Status, ChangedByAdminId = adminId, Note = note,
    });

    /// <summary>What the customer submitted. Answers come from the frozen snapshot, so later inspection changes never alter it.</summary>
    public async Task<CustomerReportDto> ReportAsync(int id, bool includeMobile, bool includePayment, CancellationToken ct)
    {
        var r = await LoadAsync(id, ct);
        var snap = r.QuoteSnapshot!;
        var answers = QuoteSnapshotReader.Read(snap).Answers.GroupBy(a => a.QuestionText)
            .Select(g => new ReportAnswerDto(g.Key, string.Join(", ", g.Select(a => a.OptionLabel)))).ToList();
        var pb = r.PickupBooking;
        var payment = !includePayment ? null : r.PayeeMethod switch
        {
            PaymentMethod.Upi => "UPI " + r.PayeeUpiId,
            PaymentMethod.BankTransfer when r.PayeeAccount is { Length: >= 4 } a => $"Bank account ending {a[^4..]} ({r.PayeeIfsc})",
            _ => null,
        };
        return new CustomerReportDto(r.Reference, r.CreatedAt, $"{snap.BrandName} {snap.ModelName} ({snap.RamGb}GB/{snap.StorageGb}GB)",
            r.CustomerName, includeMobile ? r.CustomerMobile : null, includeMobile ? r.CustomerEmail : null, r.City, r.Imei, answers,
            r.EstimatedAmount, r.Photos.Count, pb is null ? null : $"{pb.AddressLine}, {pb.Pincode}", payment);
    }

    public async Task<bool> HideFromAgentAsync(int id, CancellationToken ct)
    {
        var r = await LoadAsync(id, ct);
        return r.FirstInspectedAt is not null || r.PickupBooking?.Status == PickupStatus.Completed;
    }

    public async Task ArrivedAsync(int requestId, int agentId, CancellationToken ct)
    {
        var r = await LoadAsync(requestId, ct);
        var pb = r.PickupBooking ?? throw ApiException.NotFound("Pickup");
        if (pb.Status is PickupStatus.Completed or PickupStatus.Cancelled)
            throw new ApiException(409, "Action not allowed", $"This pickup is {pb.Status}.");
        if (pb.ArrivedAt is not null) return;
        pb.ArrivedAt = Now;
        Note(r, agentId, "Pickup agent reached the customer's location");
        await db.SaveChangesAsync(ct);
    }

    public async Task<string> SaveImeiAsync(int requestId, int adminId, string? imei, CancellationToken ct)
    {
        var value = new string((imei ?? "").Where(c => !char.IsWhiteSpace(c) && c != '-').ToArray());
        if (!ImeiRules.IsValid(value)) throw ApiException.Validation("imei", "That is not a valid 15-digit IMEI. Dial *#06# on the phone to see it.");
        var r = await LoadAsync(requestId, ct);
        if (r.Status is RequestStatus.Completed or RequestStatus.Cancelled)
            throw new ApiException(409, "Action not allowed", $"The IMEI cannot be changed once the request is {r.Status}.");
        if (r.Imei == value) return value;
        r.Imei = value;
        Note(r, adminId, "IMEI recorded: " + value);
        await db.SaveChangesAsync(ct);
        return value;
    }

    /// <summary>For when something went wrong outside the normal steps. No bill is created unless the request was paid in full.</summary>
    public async Task CloseAsync(int requestId, int adminId, CloseLeadRequest req, CancellationToken ct)
    {
        var reason = (req.Reason ?? "").Trim();
        if (reason.Length is < 5 or > 400) throw ApiException.Validation("reason", "Say why you are closing it (5 to 400 characters).");
        if (req.Status is not (RequestStatus.Completed or RequestStatus.Cancelled))
            throw ApiException.Validation("status", "A request can be closed as Completed or Cancelled.");
        var r = await LoadAsync(requestId, ct);
        if (r.Status is RequestStatus.Completed or RequestStatus.Cancelled)
            throw new ApiException(409, "Action not allowed", $"This request is already {r.Status}.");
        var by = await db.AdminUsers.Where(a => a.Id == adminId).Select(a => a.DisplayName).FirstOrDefaultAsync(ct) ?? "Owner";
        var from = r.Status;
        r.Status = req.Status;
        r.ClosedManuallyAt = Now; r.ClosedManuallyBy = by;
        if (r.PickupBooking is { Status: PickupStatus.Requested or PickupStatus.Confirmed } pb) pb.Status = PickupStatus.Cancelled;
        db.RequestStatusHistory.Add(new RequestStatusHistory
        {
            BuybackRequestId = r.Id, FromStatus = from, ToStatus = r.Status, ChangedByAdminId = adminId, Note = $"Closed by hand by {by}: {reason}",
        });
        await db.SaveChangesAsync(ct);
    }

    public async Task AddEnquiryAsync(EnquiryRequest req, CancellationToken ct)
    {
        var type = req.Type?.Trim(); var name = (req.Name ?? "").Trim(); var city = (req.City ?? "").Trim(); var message = (req.Message ?? "").Trim();
        var errors = new List<string>();
        if (type is not ("Partner" or "Internship")) errors.Add("Unknown form.");
        if (name.Length is < 2 or > 100) errors.Add("Enter your name.");
        if (!MobileNumber.TryNormalize(req.Mobile, out var mobile)) errors.Add("Enter a valid 10-digit Indian mobile number.");
        if (!string.IsNullOrWhiteSpace(req.Email) && !MobileBuyback.Api.Notifications.EmailAddress.TryNormalize(req.Email, out _)) errors.Add("Enter a valid email address, or leave it empty.");
        if (city.Length is < 2 or > 100) errors.Add("Enter your city.");
        if (message.Length is < 10 or > 1000) errors.Add("Tell us a little more (10 to 1000 characters).");
        if (errors.Count > 0) throw ApiException.Validation("enquiry", errors.ToArray());
        db.Enquiries.Add(new Enquiry { Type = type!, Name = name, Mobile = mobile, Email = string.IsNullOrWhiteSpace(req.Email) ? null : req.Email.Trim(), City = city, Message = message });
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<EnquiryDto>> EnquiriesAsync(CancellationToken ct) =>
        await db.Enquiries.AsNoTracking().OrderByDescending(e => e.CreatedAt).Take(200)
            .Select(e => new EnquiryDto(e.Id, e.Type, e.Name, e.Mobile, e.Email, e.City, e.Message, e.CreatedAt, e.HandledAt != null)).ToListAsync(ct);

    public async Task HandleEnquiryAsync(int id, CancellationToken ct)
    {
        var e = await db.Enquiries.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw ApiException.NotFound("Enquiry");
        e.HandledAt = Now;
        await db.SaveChangesAsync(ct);
    }
}
