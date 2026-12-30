using Microsoft.EntityFrameworkCore;
using MobileBuyback.Api.Admin;
using MobileBuyback.Api.Common;
using MobileBuyback.Api.Data;
using MobileBuyback.Api.Domain.Entities;
using MobileBuyback.Api.Dtos;
using MobileBuyback.Api.Import;

namespace MobileBuyback.Api.Logistics;

public class PincodeService(AppDbContext db)
{
    // ---------------- public ----------------
    public async Task<PincodeCheckResponse> CheckAsync(string? raw, CancellationToken ct)
    {
        var pin = PincodeRules.Normalize(raw) ?? throw ApiException.Validation("pincode", "Enter a valid 6-digit pincode.");
        var hit = await db.ServiceablePincodes.AsNoTracking().FirstOrDefaultAsync(p => p.Pincode == pin && p.IsActive, ct);
        return hit is not null
            ? new PincodeCheckResponse(pin, true, hit.Area, $"Good news! We offer home pickup in {(hit.Area ?? pin)}.")
            : new PincodeCheckResponse(pin, false, null, "Sorry, we do not offer home pickup at this pincode yet. You can still visit our store.");
    }

    // ---------------- admin ----------------
    public async Task<PagedResult<PincodeAdminDto>> ListAsync(string? search, int? page, int? pageSize, CancellationToken ct)
    {
        var paging = PageRequest.Normalize(page, pageSize ?? 50);
        var term = (search ?? "").Trim();
        IQueryable<ServiceablePincode> q = db.ServiceablePincodes.AsNoTracking();
        if (term.Length > 0) { var lower = term.ToLowerInvariant(); q = q.Where(p => p.Pincode.Contains(term) || (p.Area != null && p.Area.ToLower().Contains(lower))); }
        var total = await q.CountAsync(ct);
        var items = await q.OrderBy(p => p.Pincode).Skip(paging.Skip).Take(paging.PageSize)
            .Select(p => new PincodeAdminDto(p.Id, p.Pincode, p.Area, p.IsActive)).ToListAsync(ct);
        return new PagedResult<PincodeAdminDto>(items, paging.Page, paging.PageSize, total);
    }

    public async Task<PincodeAdminDto> SaveAsync(int? id, SavePincodeRequest req, CancellationToken ct)
    {
        var pin = PincodeRules.Normalize(req.Pincode) ?? throw ApiException.Validation("pincode", "Enter a valid 6-digit pincode.");
        if (await db.ServiceablePincodes.AnyAsync(p => p.Pincode == pin && p.Id != (id ?? 0), ct))
            throw new ApiException(409, "Conflict", $"The pincode {pin} is already in the list.");
        ServiceablePincode row;
        if (id is null) { row = new ServiceablePincode(); db.ServiceablePincodes.Add(row); }
        else row = await db.ServiceablePincodes.FirstOrDefaultAsync(p => p.Id == id, ct) ?? throw ApiException.NotFound("Pincode");
        row.Pincode = pin; row.Area = string.IsNullOrWhiteSpace(req.Area) ? null : req.Area.Trim(); row.IsActive = req.IsActive;
        await db.SaveChangesAsync(ct);
        return new PincodeAdminDto(row.Id, row.Pincode, row.Area, row.IsActive);
    }

    public async Task DeleteAsync(int id, CancellationToken ct)
    {
        var row = await db.ServiceablePincodes.FirstOrDefaultAsync(p => p.Id == id, ct) ?? throw ApiException.NotFound("Pincode");
        db.ServiceablePincodes.Remove(row);          // pickups keep their own copy of the pincode text, so nothing else depends on this row
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Adds new pincodes (and switches existing ones back on). Never removes anything.</summary>
    public async Task<PincodeImportResult> AddManyAsync(IReadOnlyList<PincodeEntry> entries, IReadOnlyList<string> invalid, CancellationToken ct)
    {
        var pins = entries.Select(e => e.Pincode).ToList();
        var existing = await db.ServiceablePincodes.Where(p => pins.Contains(p.Pincode)).ToListAsync(ct);
        var byPin = existing.ToDictionary(p => p.Pincode);
        int added = 0, reactivated = 0, already = 0;
        foreach (var e in entries)
        {
            if (byPin.TryGetValue(e.Pincode, out var row))
            {
                if (!row.IsActive) { row.IsActive = true; reactivated++; } else already++;
                if (row.Area is null && e.Area is not null) row.Area = e.Area;
            }
            else { db.ServiceablePincodes.Add(new ServiceablePincode { Pincode = e.Pincode, Area = e.Area, IsActive = true }); added++; }
        }
        await db.SaveChangesAsync(ct);
        return new PincodeImportResult(added, reactivated, already, invalid.Take(50).ToList());
    }

    public Task<PincodeImportResult> AddFromTextAsync(string text, CancellationToken ct)
    {
        var (valid, invalid) = PincodeRules.ParseList(text);
        if (valid.Count == 0) throw ApiException.Validation("text", "No valid 6-digit pincodes were found.");
        return AddManyAsync(valid.Select(v => new PincodeEntry(v, null)).ToList(), invalid, ct);
    }

    public Task<PincodeImportResult> AddFromFileAsync(Stream file, string fileName, CancellationToken ct)
    {
        List<SheetRow> rows;
        try { rows = SpreadsheetReader.Read(file, fileName); }
        catch (SpreadsheetException e) { throw ApiException.Validation("file", e.Message); }
        var parsed = PincodeFileParser.Parse(rows);
        if (parsed.FileErrors.Count > 0) throw ApiException.Validation("file", parsed.FileErrors.ToArray());
        return AddManyAsync(parsed.Entries, parsed.Invalid, ct);
    }
}
