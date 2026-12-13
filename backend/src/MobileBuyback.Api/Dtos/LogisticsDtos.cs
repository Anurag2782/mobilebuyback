using System.ComponentModel.DataAnnotations;
using MobileBuyback.Api.Domain.Enums;
using MobileBuyback.Api.Import;

namespace MobileBuyback.Api.Dtos;

// ----- public -----
public record PincodeCheckResponse(string Pincode, bool Serviceable, string? Area, string Message);
public record PickupSlotDto(string Id, string Label);
public record PickupDayDto(string Date, string Label, IReadOnlyList<PickupSlotDto> Slots);
public record PickupOptionsResponse(bool Enabled, IReadOnlyList<PickupDayDto> Days);

/// <summary>Sent inside the request payload when the customer chooses home pickup.</summary>
public class PickupRequestDto
{
    [Required, StringLength(300, MinimumLength = 10)] public string AddressLine { get; set; } = "";
    [MaxLength(100)] public string? Landmark { get; set; }
    [Required, StringLength(10)] public string Pincode { get; set; } = "";
    /// <summary>yyyy-MM-dd</summary>
    [Required, StringLength(10)] public string Date { get; set; } = "";
    /// <summary>Slot id such as 10:00-13:00</summary>
    [Required, StringLength(20)] public string Slot { get; set; } = "";
}

public record PickupSummaryDto(string Date, string SlotLabel, string AddressLine, string Pincode, PickupStatus Status);

// ----- admin: pickups -----
public record PickupInfoDto(int Id, string AddressLine, string? Landmark, string Pincode, string PreferredDate, string PreferredSlotId,
    string PreferredSlotLabel, PickupStatus Status, string? ConfirmedDate, string? ConfirmedSlotId, string? ConfirmedSlotLabel,
    string? AdminNote, DateTime? ConfirmedAt,
    int? AssignedAgentId, string? AssignedAgentName, string? CollectedByName, DateTime? CollectedAt);

public record PickupListItemDto(PickupInfoDto Pickup, int RequestId, string Reference, string CustomerName, string CustomerMobile, string City,
    string Device, RequestStatus RequestStatus, DateTime CreatedAt);

public class UpdatePickupRequest
{
    public PickupStatus Status { get; set; }
    [MaxLength(10)] public string? ConfirmedDate { get; set; }
    [MaxLength(20)] public string? ConfirmedSlot { get; set; }
    [MaxLength(1000)] public string? Note { get; set; }
}

public record PickupSettingsDto(bool PickupEnabled, bool SameDayEnabled, int SameDayCutoffHour, bool NextDayEnabled, IReadOnlyList<string> Slots, int MinHoursBeforeSlot);
public class SavePickupSettingsRequest
{
    public bool PickupEnabled { get; set; }
    public bool SameDayEnabled { get; set; }
    public int SameDayCutoffHour { get; set; }
    public bool NextDayEnabled { get; set; }
    [Required, MaxLength(8)] public List<string> Slots { get; set; } = new();
    public int MinHoursBeforeSlot { get; set; }
}

// ----- admin: pincodes -----
public record PincodeAdminDto(int Id, string Pincode, string? Area, bool IsActive);
public class SavePincodeRequest
{
    [Required, StringLength(10)] public string Pincode { get; set; } = "";
    [MaxLength(100)] public string? Area { get; set; }
    public bool IsActive { get; set; } = true;
}
public class BulkPincodesRequest { [Required, MaxLength(200000)] public string Text { get; set; } = ""; }
public record PincodeImportResult(int Added, int Reactivated, int AlreadyPresent, IReadOnlyList<string> Invalid);

// ----- admin: Excel/CSV price import -----
public record ImportRowDto(int RowNumber, string Brand, string Model, int? RamGb, int? StorageGb, decimal? NewValue, decimal? OldValue,
    ImportAction Action, IReadOnlyList<string> Messages);
public record ImportPreviewResponse(IReadOnlyList<string> FileErrors, IReadOnlyList<ImportRowDto> Rows, ImportSummary Summary);
public record ImportApplyResponse(int Created, int Updated, int Unchanged, int NewBrands, int NewModels);
