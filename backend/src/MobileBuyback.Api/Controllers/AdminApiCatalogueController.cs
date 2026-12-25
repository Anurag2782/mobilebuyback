using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MobileBuyback.Api.Common;
using MobileBuyback.Api.Dtos;
using MobileBuyback.Api.Import;

namespace MobileBuyback.Api.Controllers;

/// <summary>"Brands" holds the phone names the owner typed (for example "Galaxy S25"). The name is kept so the website contract does not change.</summary>
public record ApiCatalogueRequest(string[] Brands, decimal PriceFactor = 1m);
public record ApiCataloguePreviewResponse(StarterPreviewResponse Preview, IReadOnlyList<string> NotImported);

/// <summary>Owner only: find phones through the free phone-data service. Same safety rules as the starter list (preview, new phones only, hidden).</summary>
[ApiController]
[Route("api/admin/import/api-catalogue")]
[Authorize(Roles = "Admin")]   // use exactly what your other owner-only admin controllers use
public class AdminApiCatalogueController(AdminImportService import, TimeProvider time) : ControllerBase
{
    private readonly TechApiClient tech = new();
    private int AdminId => int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub"), out var id) ? id : 0;

    private async Task<ApiMapResult> FindAsync(ApiCatalogueRequest req, CancellationToken ct)
    {
        if (req.Brands is not { Length: > 0 and <= 10 }) throw ApiException.Validation("brands", "Type between 1 and 10 phone names.");
        try { return await tech.FindPhonesAsync(req.Brands, time.GetUtcNow().Year, ct); }
        catch (Exception e) when (e is HttpRequestException or JsonException or InvalidOperationException or TaskCanceledException && !ct.IsCancellationRequested)
        { throw ApiException.Validation("brands", "The phone data service could not be used right now: " + e.Message); }
    }

    [HttpPost("preview")]
    public async Task<ActionResult<ApiCataloguePreviewResponse>> Preview(ApiCatalogueRequest req, CancellationToken ct)
    {
        var found = await FindAsync(req, ct);
        var preview = await import.ApiPreviewAsync(found.Phones, req.PriceFactor, ct);
        return new ApiCataloguePreviewResponse(preview, found.Skipped);
    }

    [HttpPost("apply")]
    public async Task<ActionResult<ImportApplyResponse>> Apply(ApiCatalogueRequest req, CancellationToken ct)
    {
        var found = await FindAsync(req, ct);
        return await import.ApiApplyAsync(found.Phones, req.PriceFactor, AdminId, ct);
    }
}
