using System.ComponentModel.DataAnnotations;
using MobileBuyback.Api.Import;

namespace MobileBuyback.Api.Dtos;

public class StarterRequest
{
    /// <summary>1 = prices as calculated. 0.9 = 10 % lower, 1.1 = 10 % higher.</summary>
    [Range(0.5, 1.5)] public decimal PriceFactor { get; set; } = 1m;
}

/// <summary>Like the Excel preview, plus how many phones of the starter list the store already has (those are never touched).</summary>
public record StarterPreviewResponse(IReadOnlyList<string> FileErrors, IReadOnlyList<ImportRowDto> Rows, ImportSummary Summary, int AlreadyInCatalogue, int TotalInStarterList);

/// <summary>How many of a brand's versions customers can see right now.</summary>
public record BrandVisibilityDto(int BrandId, string Brand, int Models, int Variants, int Visible, int Hidden, int HiddenWithoutPrice);

public class SetVisibilityRequest { public bool Visible { get; set; } }
