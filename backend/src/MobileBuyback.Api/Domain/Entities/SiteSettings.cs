using MobileBuyback.Api.Domain.Enums;

namespace MobileBuyback.Api.Domain.Entities;

/// <summary>Single-row table: how the customer website looks.</summary>
public class SiteSettings : BaseEntity
{
    public CatalogueImageMode ImageMode { get; set; } = CatalogueImageMode.None;
    /// <summary>Ask for a one-time code from the customer at pickup arrival and before payment.</summary>
    public bool RequireOtp { get; set; }
}
