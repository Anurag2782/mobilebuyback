using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MobileBuyback.Api.Common;
using MobileBuyback.Api.Data;
using MobileBuyback.Api.Domain.Entities;
using MobileBuyback.Api.Domain.Enums;
using MobileBuyback.Api.Dtos;
using MobileBuyback.Api.Quotes;
using MobileBuyback.Api.Valuation;

namespace MobileBuyback.Api.Requests;

public class ShopOptions
{
    public const string SectionName = "Shop";
    public string Name { get; set; } = "Recell Hub";
    public string Phone { get; set; } = "+91 8368094106";
    public string Address { get; set; } = "Recellhub L-32 J J COLONY WAZIRPUR DELHI 110052";
    /// <summary>Optional. Printed on the bill when set.</summary>
    public string Gstin { get; set; } = "";
    public string PickupNextSteps { get; set; } =
        "We have received your pickup request. The store will call you to confirm the date and time. Please keep your phone, its charger and a valid ID ready.";
    public string NextSteps { get; set; } =
        "Please visit the store with your phone, charger and a valid ID, or call the store. Quote this reference number.";
}

public static class ConsentTerms { public const string CurrentVersion = "2026-06-v1"; }

public class BuybackSubmissionService(
    AppDbContext db, QuoteService quotes, PhotoStorage storage, TimeProvider time,
    IOptions<UploadOptions> uploadOptions, IOptions<ShopOptions> shopOptions, MobileBuyback.Api.Logistics.PickupService pickups,
    MobileBuyback.Api.Notifications.EmailQueue emailQueue, IOptions<MobileBuyback.Api.Notifications.EmailOptions> emailOptions)
{
    public static List<string> ValidatePayload(SubmitRequestPayload p)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(p, new ValidationContext(p), results, validateAllProperties: true);
        var errors = results.Select(r => r.ErrorMessage ?? "Invalid value.").ToList();
        if (!p.ConsentAccepted) errors.Add("You must accept the estimate and inspection terms.");
        if (!MobileNumber.TryNormalize(p.Mobile, out _)) errors.Add("Enter a valid 10-digit Indian mobile number.");
        if (!string.IsNullOrWhiteSpace(p.Email) && !MobileBuyback.Api.Notifications.EmailAddress.TryNormalize(p.Email, out _)) errors.Add("Enter a valid email address, or leave it empty.");
        if (p.Payee is { } pay) errors.AddRange(MobileBuyback.Api.Quotes.PayeeRules.Validate(pay.Method, (pay.Name ?? "").Trim(), (pay.UpiId ?? "").Trim(),
            (pay.AccountNumber ?? "").Trim(), (pay.Ifsc ?? "").Trim().ToUpperInvariant()));
        return errors;
    }

    public async Task<SubmissionResponse> SubmitAsync(SubmitRequestPayload p, IReadOnlyList<IFormFile> photos, CancellationToken ct)
    {
        var problems = ValidatePayload(p);
        if (problems.Count > 0) throw ApiException.Validation("payload", problems.ToArray());
        MobileNumber.TryNormalize(p.Mobile, out var mobile);
        MobileBuyback.Api.Notifications.EmailAddress.TryNormalize(p.Email, out var customerEmail);

        // Authoritative recalculation. The browser's number is never trusted.
        var quote = await quotes.ComputeAsync(p.VariantId, p.OptionIds, ct);
        var result = quote.Result;
        if (result.Outcome == QuoteOutcome.Ineligible || result.FinalEstimate is null)
            throw new ApiException(422, "Cannot be submitted",
                "The store cannot buy this phone with the selected condition.",
                extensions: new Dictionary<string, object?> { ["reasons"] = result.IneligibleReasons });

        if (p.ExpectedEstimate is { } expected && expected != result.FinalEstimate)
            throw new ApiException(409, "Estimate changed",
                "The estimate has changed since you last saw it. Please review the new estimate.",
                extensions: new Dictionary<string, object?> { ["currentEstimate"] = result.FinalEstimate });

        // Validate photos BEFORE saving anything.
        var uploads = uploadOptions.Value;
        if (photos.Count < uploads.MinCustomerPhotos)
            throw ApiException.Validation("photos", $"Add at least {uploads.MinCustomerPhotos} photos of the phone (front and back).");
        var checks = new List<PhotoCheck>();
        foreach (var f in photos)
        {
            var header = new byte[12];
            await using var s = f.OpenReadStream();
            var n = await s.ReadAsync(header.AsMemory(0, header.Length), ct);
            checks.Add(new PhotoCheck(f.FileName, f.ContentType, f.Length, header[..n]));
        }
        var photoErrors = PhotoValidator.Validate(checks, uploads.MaxFiles, uploads.MaxFileSizeBytes);
        if (photoErrors.Count > 0) throw ApiException.Validation("photos", photoErrors.ToArray());

        // Home pickup (optional): validated BEFORE anything is saved.
        var booking = p.Pickup is null ? null : await pickups.BuildBookingAsync(p.Pickup, ct);

        var now = time.GetUtcNow().UtcDateTime;
        var saved = new List<StoredPhoto>();
        try
        {
            foreach (var f in photos) saved.Add(await storage.SaveAsync(f, ct));

            var reference = await NewUniqueReferenceAsync(now, ct);
            var token = SecureTokens.NewStatusToken();
            var request = new BuybackRequest
            {
                Reference = reference,
                CustomerName = p.CustomerName.Trim(),
                CustomerMobile = mobile,
                CustomerEmail = string.IsNullOrEmpty(customerEmail) ? null : customerEmail,
                PayeeMethod = p.Payee?.Method,
                PayeeName = p.Payee?.Name?.Trim(),
                PayeeUpiId = p.Payee?.Method == PaymentMethod.Upi ? p.Payee.UpiId?.Trim() : null,
                PayeeAccount = p.Payee?.Method == PaymentMethod.BankTransfer ? p.Payee.AccountNumber?.Trim() : null,
                PayeeIfsc = p.Payee?.Method == PaymentMethod.BankTransfer ? p.Payee.Ifsc?.Trim().ToUpperInvariant() : null,
                City = p.City.Trim(),
                DeviceVariantId = quote.VariantId,
                EstimatedAmount = result.FinalEstimate.Value,
                Status = RequestStatus.New,
                ConsentAcceptedAt = now,
                ConsentVersion = ConsentTerms.CurrentVersion,
                StatusTokenHash = SecureTokens.Hash(token),
                PickupBooking = booking,
                QuoteSnapshot = QuoteSnapshotBuilder.Build(quote.Brand, quote.Model, quote.RamGb, quote.StorageGb, quote.Request, result),
                Photos = saved.Select(x => new RequestPhoto
                {
                    StoredFileName = x.StoredFileName, OriginalFileName = x.OriginalFileName,
                    ContentType = x.ContentType, SizeBytes = x.SizeBytes
                }).ToList(),
                StatusHistory = new List<RequestStatusHistory>
                {
                    new() { FromStatus = null, ToStatus = RequestStatus.New, Note = booking is null ? "Request submitted by customer" : "Request submitted by customer (home pickup requested)" }
                }
            };
            db.BuybackRequests.Add(request);
            await db.SaveChangesAsync(ct);   // request + snapshot + photos + history are saved in one transaction

            var shop = shopOptions.Value;
            // Email the reference number so a forgotten one can always be found (queued: never slows the customer down).
            if (request.CustomerEmail is not null) emailQueue.Enqueue(MobileBuyback.Api.Notifications.EmailTemplates.RequestReceived(customerEmail, shop.Name, reference,
                $"{quote.Brand} {quote.Model}", emailOptions.Value.Link("/track?reference=" + reference)));
            return new SubmissionResponse(reference, token, $"{quote.Brand} {quote.Model} ({quote.RamGb}GB/{quote.StorageGb}GB)",
                result.FinalEstimate.Value, result.Outcome, result.Warnings, result.Disclaimer, booking is null ? shop.NextSteps : shop.PickupNextSteps,
                shop.Name, shop.Phone, shop.Address, booking is null ? null : MobileBuyback.Api.Logistics.PickupService.Summary(booking));
        }
        catch
        {
            storage.DeleteQuietly(saved);   // do not leave orphaned files if saving failed
            throw;
        }
    }

    public async Task<RequestStatusResponse> GetStatusAsync(string reference, string? token, CancellationToken ct)
    {
        var row = await db.BuybackRequests.AsNoTracking()
            .Where(r => r.Reference == reference)
            .Select(r => new
            {
                r.Reference, r.Status, r.EstimatedAmount, r.FinalOfferAmount, r.StatusTokenHash,
                Device = r.QuoteSnapshot!.BrandName + " " + r.QuoteSnapshot.ModelName
            })
            .FirstOrDefaultAsync(ct);

        // Same 404 for "unknown reference" and "wrong token" so references cannot be probed.
        if (row is null || string.IsNullOrEmpty(token) || !SecureTokens.HashMatches(token, row.StatusTokenHash))
            throw ApiException.NotFound("Request");

        return new RequestStatusResponse(row.Reference, row.Device, row.Status, row.EstimatedAmount, row.FinalOfferAmount);
    }

    private async Task<string> NewUniqueReferenceAsync(DateTime now, CancellationToken ct)
    {
        for (var i = 0; i < 5; i++)
        {
            var candidate = SecureTokens.NewReference(now);
            if (!await db.BuybackRequests.AnyAsync(r => r.Reference == candidate, ct)) return candidate;
        }
        throw new InvalidOperationException("Could not generate a unique request reference.");
    }
}
