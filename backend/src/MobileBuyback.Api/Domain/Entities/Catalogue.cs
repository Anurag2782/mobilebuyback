namespace MobileBuyback.Api.Domain.Entities;

public class Brand : BaseEntity
{
    public string Name { get; set; } = "";
    public string Slug { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }
    /// <summary>Stored file name of the uploaded picture (null = none).</summary>
    public string? ImageFile { get; set; }
    public List<DeviceModel> Models { get; set; } = new();
}

public class DeviceModel : BaseEntity
{
    public int BrandId { get; set; }
    public Brand? Brand { get; set; }
    public string Name { get; set; } = "";
    public string Slug { get; set; } = "";
    public int? ReleaseYear { get; set; }
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    public string? ImageFile { get; set; }
    public List<DeviceVariant> Variants { get; set; } = new();
}

public class DeviceVariant : BaseEntity
{
    public int DeviceModelId { get; set; }
    public DeviceModel? DeviceModel { get; set; }
    public int RamGb { get; set; }
    public int StorageGb { get; set; }
    /// <summary>Shop's buyback value for a fully working device in reference condition (INR). Set by the admin.</summary>
    public decimal BaseBuybackValue { get; set; }
    public DateTime BaseValueUpdatedAt { get; set; }
    public bool IsActive { get; set; } = true;
}
