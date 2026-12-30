using Microsoft.EntityFrameworkCore;
using MobileBuyback.Api.Common;
using MobileBuyback.Api.Data;
using MobileBuyback.Api.Domain.Entities;
using MobileBuyback.Api.Domain.Enums;
using MobileBuyback.Api.Dtos;
using MobileBuyback.Api.Requests;

namespace MobileBuyback.Api.Admin;

/// <summary>Staff ID number and photo, and who is handling a request.</summary>
public class StaffProfileService(AppDbContext db, PhotoStorage storage)
{
    private const long MaxBytes = 400 * 1024;

    private StaffProfileDto ToDto(AdminUser a) => new(a.Id, a.DisplayName, a.Role == StaffRole.Admin ? "Store owner" : "Pickup agent", a.StaffCode, Photo(a.PhotoFile));

    /// <summary>Staff photos are small and never public: they travel inside the response that is already protected.</summary>
    private string? Photo(string? file)
    {
        if (file is null || !storage.TryResolve(file, out var path)) return null;
        var type = Path.GetExtension(file) switch { ".png" => "image/png", ".webp" => "image/webp", _ => "image/jpeg" };
        return $"data:{type};base64,{Convert.ToBase64String(File.ReadAllBytes(path))}";
    }

    public async Task<IReadOnlyList<StaffProfileDto>> ListAsync(CancellationToken ct) =>
        (await db.AdminUsers.AsNoTracking().OrderBy(a => a.Role).ThenBy(a => a.DisplayName).ToListAsync(ct)).Select(ToDto).ToList();

    /// <summary>The pickup person (collector, else the assigned agent) followed by the store owner.</summary>
    public async Task<IReadOnlyList<StaffProfileDto>> PeopleAsync(int requestId, CancellationToken ct)
    {
        var b = await db.PickupBookings.AsNoTracking().Where(x => x.BuybackRequestId == requestId)
            .Select(x => new { x.AssignedAgentId, x.CollectedByAdminId }).FirstOrDefaultAsync(ct);
        var people = new List<StaffProfileDto>();
        var agentId = b?.CollectedByAdminId ?? b?.AssignedAgentId;
        var agent = agentId is null ? null : await db.AdminUsers.AsNoTracking().FirstOrDefaultAsync(a => a.Id == agentId && a.Role == StaffRole.PickupAgent, ct);
        if (agent is not null) people.Add(ToDto(agent));
        var owner = await db.AdminUsers.AsNoTracking().Where(a => a.Role == StaffRole.Admin && a.IsActive).OrderBy(a => a.Id).FirstOrDefaultAsync(ct);
        if (owner is not null) people.Add(ToDto(owner));
        return people;
    }

    private async Task<AdminUser> LoadAsync(int id, CancellationToken ct) =>
        await db.AdminUsers.FirstOrDefaultAsync(a => a.Id == id, ct) ?? throw ApiException.NotFound("Staff member");

    public async Task<StaffProfileDto> SaveAsync(int id, SaveStaffProfileRequest req, CancellationToken ct)
    {
        var a = await LoadAsync(id, ct);
        var name = (req.Name ?? "").Trim();
        if (name.Length is < 2 or > 100) throw ApiException.Validation("name", "Enter the name.");
        var code = (req.StaffCode ?? "").Trim();
        if (code.Length > 30) throw ApiException.Validation("staffCode", "The ID number can be at most 30 characters.");
        a.DisplayName = name; a.StaffCode = code.Length == 0 ? null : code;
        await db.SaveChangesAsync(ct);
        return ToDto(a);
    }

    public async Task<StaffProfileDto> SetPhotoAsync(int id, IFormFile? file, CancellationToken ct)
    {
        var a = await LoadAsync(id, ct);
        var old = a.PhotoFile;
        StoredPhoto? stored = null;
        if (file is not null)
        {
            var header = new byte[12];
            await using (var stream = file.OpenReadStream()) { var n = await stream.ReadAtLeastAsync(header, header.Length, false, ct); header = header[..n]; }
            var errors = PhotoValidator.Validate(new[] { new PhotoCheck(file.FileName, file.ContentType, file.Length, header) }, 1, MaxBytes);
            if (errors.Count > 0) throw ApiException.Validation("file", errors.ToArray());
            stored = await storage.SaveAsync(file, ct);
        }
        a.PhotoFile = stored?.StoredFileName;
        await db.SaveChangesAsync(ct);
        if (old is not null) storage.DeleteQuietly(new[] { new StoredPhoto(old, "", "", 0) });
        return ToDto(a);
    }
}
