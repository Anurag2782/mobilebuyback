using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MobileBuyback.Api.Common;
using MobileBuyback.Api.Data;
using MobileBuyback.Api.Domain.Entities;
using MobileBuyback.Api.Domain.Enums;
using MobileBuyback.Api.Dtos;
using MobileBuyback.Api.Notifications;
using MobileBuyback.Api.Requests;
using MobileBuyback.Api.Valuation;

namespace MobileBuyback.Api.Invoicing;

/// <summary>
/// The purchase bill. Issued automatically when a request becomes Completed (paid in full), numbered per financial year, and
/// emailed to the customer with a private link. Failing to send the email never undoes the bill: the owner can send it again.
/// </summary>
public class InvoiceService(AppDbContext db, TimeProvider time, IOptions<ShopOptions> shop, IOptions<EmailOptions> email,
    IEmailSender sender, ILogger<InvoiceService> logger)
{
    private static ApiException Refused(IEnumerable<string> messages) =>
        new(409, "Action not allowed", "This action is not allowed for the request in its current state.",
            new Dictionary<string, string[]> { ["invoice"] = messages.ToArray() });

    private static InvoiceViewDto Read(Invoice i) =>
        JsonSerializer.Deserialize<InvoiceViewDto>(i.DataJson, SnapshotJson.Options) ?? throw new InvalidOperationException("Bill data is damaged.");

    /// <summary>Questions and the answers that applied at the end: the inspected ones when an inspection was done, else the customer's.</summary>
    private static List<InvoiceLineDto> ConditionLines(BuybackRequest r)
    {
        var answers = new List<SnapshotAnswer>();
        if (r.InspectionAnswersJson is not null)
        {
            try { answers = JsonSerializer.Deserialize<List<SnapshotAnswer>>(r.InspectionAnswersJson, SnapshotJson.Options) ?? new(); } catch (JsonException) { }
        }
        if (answers.Count == 0) answers = QuoteSnapshotReader.Read(r.QuoteSnapshot!).Answers.ToList();
        return answers.GroupBy(a => a.QuestionText).Select(g => new InvoiceLineDto(g.Key, string.Join(", ", g.Select(a => a.OptionLabel)))).ToList();
    }

    public record Issued(Invoice Invoice, string Token);

    /// <summary>Creates the bill if it does not exist yet. Returns null when one already exists (use Send to get a fresh link).</summary>
    public async Task<Issued?> IssueAsync(int requestId, CancellationToken ct)
    {
        var r = await db.BuybackRequests.Include(x => x.QuoteSnapshot).Include(x => x.Payments).Include(x => x.PickupBooking)
            .FirstOrDefaultAsync(x => x.Id == requestId, ct) ?? throw ApiException.NotFound("Request");
        var exists = await db.Invoices.AnyAsync(i => i.BuybackRequestId == requestId, ct);
        var paid = r.Payments.Sum(p => p.Amount);
        var problems = InvoiceRules.CanIssue(r.Status, r.FinalOfferAmount, paid, exists);
        if (exists) return null;
        if (problems.Count > 0) throw Refused(problems);

        var now = time.GetUtcNow().UtcDateTime;
        var fy = InvoiceRules.FinancialYear(now);
        var s = shop.Value;
        var token = SecureTokens.NewStatusToken();
        var snap = r.QuoteSnapshot!;

        for (var attempt = 0; attempt < 5; attempt++)
        {
            var next = (await db.Invoices.Where(i => i.FinancialYear == fy).MaxAsync(i => (int?)i.Sequence, ct) ?? 0) + 1;
            var number = InvoiceRules.Number(fy, next);
            var view = new InvoiceViewDto("Purchase Bill / Buyback Receipt", s.Name, s.Address, s.Phone, string.IsNullOrWhiteSpace(s.Gstin) ? null : s.Gstin,
                number, now, r.Reference, r.CustomerName, r.CustomerMobile, r.CustomerEmail, r.City,
                $"{snap.BrandName} {snap.ModelName} ({snap.RamGb}GB/{snap.StorageGb}GB)", ConditionLines(r), r.FinalOfferAmount!.Value,
                r.Payments.OrderBy(p => p.PaidAt).Select(p => new InvoicePaymentDto(p.PaidAt, p.Method.ToString(), p.PaymentReference, p.Amount)).ToList(),
                r.PickupBooking?.CollectedByName, r.PickupBooking?.CollectedAt, InvoiceRules.Declaration,
                r.IdType is null ? null : r.IdType + (r.IdNumber is null ? "" : " " + r.IdNumber));
            var inv = new Invoice
            {
                BuybackRequestId = requestId, Number = number, FinancialYear = fy, Sequence = next, IssuedAt = now, Amount = r.FinalOfferAmount.Value,
                DataJson = JsonSerializer.Serialize(view, SnapshotJson.Options), AccessTokenHash = SecureTokens.Hash(token),
            };
            db.Invoices.Add(inv);
            r.StatusHistory.Add(new RequestStatusHistory { FromStatus = r.Status, ToStatus = r.Status, Note = $"Bill {number} issued" });
            try { await db.SaveChangesAsync(ct); return new Issued(inv, token); }
            catch (DbUpdateException)
            {
                // Two bills at the same moment took the same number, or the same request was billed twice: forget this attempt and look again.
                db.Entry(inv).State = EntityState.Detached;
                var hist = r.StatusHistory.Last(); db.Entry(hist).State = EntityState.Detached; r.StatusHistory.Remove(hist);
                if (await db.Invoices.AnyAsync(i => i.BuybackRequestId == requestId, ct)) return null;
            }
        }
        throw new ApiException(503, "Try again", "The bill number could not be reserved. Please try again.");
    }

    private EmailSendResult? NotConfigured(string? link) =>
        link is null ? new EmailSendResult(false, "The public website address is not set on the server (Email__PublicBaseUrl).") : null;

    /// <summary>Makes a NEW private link (the old one stops working) and emails it. The result is recorded on the bill.</summary>
    private async Task<EmailSendResult> SendCoreAsync(Invoice inv, string? knownToken, string to, CancellationToken ct)
    {
        var token = knownToken ?? SecureTokens.NewStatusToken();
        var link = email.Value.Link("/bill/" + token);
        var result = NotConfigured(link);
        if (result is null)
        {
            var view = Read(inv);
            result = await sender.SendAsync(EmailTemplates.Bill(to, shop.Value.Name, inv.Number, inv.Amount, view.Device, link!), ct);
        }
        if (knownToken is null) inv.AccessTokenHash = SecureTokens.Hash(token);      // rotate only when we generated a new one
        inv.EmailedTo = to;
        if (result.Sent) { inv.EmailedAt = time.GetUtcNow().UtcDateTime; inv.EmailError = null; }
        else inv.EmailError = result.Error is { Length: > 300 } e ? e[..300] : result.Error;
        return result;
    }

    /// <summary>Used when a request is completed: issue the bill and email it. Never throws, because the status change already succeeded.</summary>
    public async Task IssueAndSendQuietlyAsync(int requestId, CancellationToken ct)
    {
        try
        {
            var issued = await IssueAsync(requestId, ct);
            if (issued is null) return;
            var to = await db.BuybackRequests.Where(r => r.Id == requestId).Select(r => r.CustomerEmail).FirstAsync(ct);
            if (string.IsNullOrWhiteSpace(to)) { issued.Invoice.EmailError = "No email address on this request."; await db.SaveChangesAsync(ct); return; }
            await SendCoreAsync(issued.Invoice, issued.Token, to, ct);
            await db.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Issuing or sending the bill for request {RequestId} failed", requestId);
        }
    }

    // ---------------- owner ----------------
    public async Task<InvoiceAdminDto> GetAdminAsync(int requestId, CancellationToken ct)
    {
        var email = await db.BuybackRequests.AsNoTracking().Where(r => r.Id == requestId).Select(r => new { r.CustomerEmail }).FirstOrDefaultAsync(ct)
            ?? throw ApiException.NotFound("Request");
        var inv = await db.Invoices.AsNoTracking().FirstOrDefaultAsync(i => i.BuybackRequestId == requestId, ct);
        return inv is null ? new InvoiceAdminDto(false, null, null, null, email.CustomerEmail, null, null, null, null)
            : new InvoiceAdminDto(true, inv.Number, inv.IssuedAt, inv.Amount, email.CustomerEmail, inv.EmailedAt, inv.EmailedTo, inv.EmailError, Read(inv));
    }

    public async Task<InvoiceAdminDto> IssueManuallyAsync(int requestId, CancellationToken ct)
    {
        await IssueAsync(requestId, ct);
        return await GetAdminAsync(requestId, ct);
    }

    /// <summary>Email (again) to the address on the request, or to a corrected address that is then saved on the request.</summary>
    public async Task<InvoiceAdminDto> SendAsync(int requestId, int adminId, string? newEmail, CancellationToken ct)
    {
        var r = await db.BuybackRequests.Include(x => x.Invoice).FirstOrDefaultAsync(x => x.Id == requestId, ct) ?? throw ApiException.NotFound("Request");
        if (r.Invoice is null) throw Refused(new[] { "There is no bill yet. Complete the purchase first." });

        string to;
        if (!string.IsNullOrWhiteSpace(newEmail))
        {
            if (!EmailAddress.TryNormalize(newEmail, out to)) throw ApiException.Validation("email", "Enter a valid email address.");
            if (!string.Equals(r.CustomerEmail, to, StringComparison.OrdinalIgnoreCase))
            {
                r.StatusHistory.Add(new RequestStatusHistory { FromStatus = r.Status, ToStatus = r.Status, ChangedByAdminId = adminId, Note = "Customer email address updated" });
                r.CustomerEmail = to;
            }
        }
        else if (!string.IsNullOrWhiteSpace(r.CustomerEmail)) to = r.CustomerEmail;
        else throw ApiException.Validation("email", "This request has no email address. Enter one.");

        var result = await SendCoreAsync(r.Invoice, knownToken: null, to, ct);
        r.StatusHistory.Add(new RequestStatusHistory { FromStatus = r.Status, ToStatus = r.Status, ChangedByAdminId = adminId,
            Note = result.Sent ? $"Bill {r.Invoice.Number} emailed to the customer" : $"Bill {r.Invoice.Number} could not be emailed: {result.Error}" });
        await db.SaveChangesAsync(ct);
        return await GetAdminAsync(requestId, ct);
    }

    // ---------------- customer ----------------
    public async Task<InvoiceViewDto> ViewByTokenAsync(string? token, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length > 100) throw ApiException.NotFound("Bill");
        var hash = SecureTokens.Hash(token);
        var inv = await db.Invoices.AsNoTracking().FirstOrDefaultAsync(i => i.AccessTokenHash == hash, ct) ?? throw ApiException.NotFound("Bill");
        return Read(inv);
    }

    /// <summary>Same proof as the tracking page: reference + the mobile number given. Same 404 for every failure.</summary>
    public async Task<InvoiceViewDto> ViewByReferenceAsync(string? reference, string? mobile, CancellationToken ct)
    {
        var refText = (reference ?? "").Trim().ToUpperInvariant();
        if (refText.Length == 0 || !MobileNumber.TryNormalize(mobile, out var m)) throw ApiException.NotFound("Bill");
        var inv = await db.Invoices.AsNoTracking().Where(i => i.BuybackRequest!.Reference == refText && i.BuybackRequest.CustomerMobile == m).FirstOrDefaultAsync(ct)
            ?? throw ApiException.NotFound("Bill");
        return Read(inv);
    }
}
