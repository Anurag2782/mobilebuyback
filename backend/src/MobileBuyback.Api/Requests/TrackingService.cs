using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MobileBuyback.Api.Common;
using MobileBuyback.Api.Data;
using MobileBuyback.Api.Dtos;
using MobileBuyback.Api.Logistics;

namespace MobileBuyback.Api.Requests;

/// <summary>"Where is my request?" The customer proves it is theirs with the reference number AND the mobile number they gave.</summary>
public class TrackingService(AppDbContext db, IOptions<ShopOptions> shop)
{
    public async Task<TrackingResponse> TrackAsync(string? reference, string? mobile, CancellationToken ct)
    {
        var refText = (reference ?? "").Trim().ToUpperInvariant();
        var r = refText.Length == 0 ? null : await db.BuybackRequests.AsNoTracking()
            .Include(x => x.QuoteSnapshot).Include(x => x.PickupBooking).Include(x => x.Payments)
            .FirstOrDefaultAsync(x => x.Reference == refText, ct);
        // Same 404 for "no such reference" and "wrong mobile number", so references cannot be probed.
        if (r is null || !MobileNumber.TryNormalize(mobile, out var m) || m != r.CustomerMobile) throw ApiException.NotFound("Request");

        var pb = r.PickupBooking;
        string? when = pb is null ? null : $"{(pb.ConfirmedDate ?? pb.PreferredDate):dd MMM}, {PickupSlots.LabelFor(pb.ConfirmedSlot ?? pb.PreferredSlot)}";
        var view = TrackingTimeline.Build(r.Status, pb?.Status, r.FinalOfferAmount, when);
        var s = shop.Value;
        return new TrackingResponse(r.Reference, $"{r.QuoteSnapshot!.BrandName} {r.QuoteSnapshot.ModelName} ({r.QuoteSnapshot.RamGb}GB/{r.QuoteSnapshot.StorageGb}GB)",
            r.Status, view.StatusTitle, view.StatusMessage, r.EstimatedAmount, r.FinalOfferAmount, r.FinalOfferReason, r.Payments.Sum(p => p.Amount), r.CreatedAt,
            view.Steps.ToList(),
            pb is null ? null : new PickupTrackingDto(pb.Status, when!, pb.AddressLine, pb.Pincode),
            s.Name, s.Phone, s.Address);
    }
}
