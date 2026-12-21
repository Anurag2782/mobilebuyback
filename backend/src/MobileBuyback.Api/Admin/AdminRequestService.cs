using Microsoft.EntityFrameworkCore;
using MobileBuyback.Api.Common;
using MobileBuyback.Api.Data;
using MobileBuyback.Api.Domain.Entities;
using MobileBuyback.Api.Domain.Enums;
using MobileBuyback.Api.Dtos;
using MobileBuyback.Api.Logistics;
using MobileBuyback.Api.Valuation;

namespace MobileBuyback.Api.Admin;

public class AdminRequestService(AppDbContext db)
{
    public async Task<DashboardResponse> DashboardAsync(CancellationToken ct)
    {
        var grouped = await db.BuybackRequests.AsNoTracking()
            .GroupBy(r => r.Status).Select(g => new { Status = g.Key, Count = g.Count() }).ToListAsync(ct);
        int Count(RequestStatus s) => grouped.Where(g => g.Status == s).Select(g => g.Count).FirstOrDefault();

        var pendingPickups = await db.PickupBookings.CountAsync(b => b.Status == PickupStatus.Requested, ct);
        var counts = new DashboardCounts(grouped.Sum(g => g.Count), Count(RequestStatus.New), Count(RequestStatus.UnderReview),
            Count(RequestStatus.OfferMade), Count(RequestStatus.Accepted), Count(RequestStatus.Completed),
            Count(RequestStatus.Rejected), Count(RequestStatus.Cancelled), pendingPickups);

        var recent = await FetchList(db.BuybackRequests.AsNoTracking().OrderByDescending(r => r.CreatedAt).Take(5), ct);
        return new DashboardResponse(counts, recent);
    }

    public async Task<PagedResult<RequestListItemDto>> ListAsync(string? search, RequestStatus? status, DateTime? from, DateTime? to,
        int? page, int? pageSize, CancellationToken ct)
    {
        var paging = PageRequest.Normalize(page, pageSize);
        IQueryable<BuybackRequest> q = db.BuybackRequests.AsNoTracking();

        var term = SearchTerm.Parse(search);
        if (!term.IsEmpty)
        {
            var text = term.ReferenceText; var digits = term.Digits; var useDigits = digits.Length >= 4;
            q = q.Where(r => r.Reference.Contains(text) || (useDigits && r.CustomerMobile.Contains(digits)));
        }
        if (status is not null) q = q.Where(r => r.Status == status);
        if (from is not null) { var f = DateTime.SpecifyKind(from.Value.Date, DateTimeKind.Utc); q = q.Where(r => r.CreatedAt >= f); }
        if (to is not null) { var t = DateTime.SpecifyKind(to.Value.Date.AddDays(1), DateTimeKind.Utc); q = q.Where(r => r.CreatedAt < t); }

        var total = await q.CountAsync(ct);
        var items = await FetchList(q.OrderByDescending(r => r.CreatedAt).Skip(paging.Skip).Take(paging.PageSize), ct);
        return new PagedResult<RequestListItemDto>(items, paging.Page, paging.PageSize, total);
    }

    // Raw columns are fetched from the database; the readable device label is built in memory.
    private record ListRow(int Id, string Reference, string CustomerName, string CustomerMobile, string City,
        string Brand, string Model, int RamGb, int StorageGb, decimal EstimatedAmount, decimal? FinalOfferAmount,
        RequestStatus Status, QuoteOutcome Outcome, int PhotoCount, DateTime CreatedAt, bool HasPickup);

    private static async Task<List<RequestListItemDto>> FetchList(IQueryable<BuybackRequest> q, CancellationToken ct)
    {
        var rows = await q.Select(r => new ListRow(
                r.Id, r.Reference, r.CustomerName, r.CustomerMobile, r.City,
                r.QuoteSnapshot!.BrandName, r.QuoteSnapshot.ModelName, r.QuoteSnapshot.RamGb, r.QuoteSnapshot.StorageGb,
                r.EstimatedAmount, r.FinalOfferAmount, r.Status, r.QuoteSnapshot.Outcome, r.Photos.Count, r.CreatedAt, r.PickupBooking != null))
            .ToListAsync(ct);
        return rows.Select(x => new RequestListItemDto(x.Id, x.Reference, x.CustomerName, x.CustomerMobile, x.City,
            $"{x.Brand} {x.Model} {x.RamGb}/{x.StorageGb}GB", x.EstimatedAmount, x.FinalOfferAmount, x.Status, x.Outcome,
            x.PhotoCount, x.CreatedAt, x.HasPickup)).ToList();
    }

    public async Task<RequestDetailDto> GetAsync(int id, CancellationToken ct)
    {
        var r = await db.BuybackRequests.AsNoTracking()
            .Include(x => x.QuoteSnapshot).Include(x => x.PickupBooking).Include(x => x.Photos).Include(x => x.StatusHistory).Include(x => x.Payments)
            .AsSplitQuery()
            .FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw ApiException.NotFound("Request");

        return new RequestDetailDto(r.Id, r.Reference, r.Status, r.CustomerName, r.CustomerMobile, r.City, r.CreatedAt,
            r.ConsentAcceptedAt, r.ConsentVersion, r.EstimatedAmount, r.FinalOfferAmount, r.FinalOfferReason, r.FinalOfferAt,
            r.InternalNotes, QuoteSnapshotReader.Read(r.QuoteSnapshot!),
            r.Photos.OrderBy(p => p.Id).Select(p => new PhotoDto(p.Id, p.OriginalFileName, p.ContentType, p.SizeBytes)).ToList(),
            r.StatusHistory.OrderBy(h => h.CreatedAt).ThenBy(h => h.Id)
                .Select(h => new StatusHistoryDto(h.FromStatus, h.ToStatus, h.Note, h.ChangedByAdminId, h.CreatedAt)).ToList(),
            r.Payments.OrderBy(p => p.PaidAt)
                .Select(p => new PaymentDto(p.Id, p.Amount, p.Method, p.PaymentReference, p.PaidAt, p.Notes)).ToList(),
            r.Payments.Sum(p => p.Amount), StatusTransitions.ManuallySettable(r.Status),
            r.PickupBooking is null ? null : PickupService.ToInfo(r.PickupBooking), r.CustomerEmail, r.InspectedAmount, r.Status == RequestStatus.Rejected);
    }

    public async Task UpdateNotesAsync(int id, string? notes, CancellationToken ct)
    {
        var r = await db.BuybackRequests.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw ApiException.NotFound("Request");
        r.InternalNotes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        await db.SaveChangesAsync(ct);
    }

    public async Task<RequestPhoto> GetPhotoAsync(int requestId, int photoId, CancellationToken ct) =>
        await db.RequestPhotos.AsNoTracking().FirstOrDefaultAsync(p => p.Id == photoId && p.BuybackRequestId == requestId, ct)
        ?? throw ApiException.NotFound("Photo");
}
