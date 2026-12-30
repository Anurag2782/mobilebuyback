using MobileBuyback.Api.Domain.Enums;

namespace MobileBuyback.Api.Domain.Entities;

/// <summary>A pincode the store serves for home pickup. The list is managed by the owner (or imported from Excel/CSV).</summary>
public class ServiceablePincode : BaseEntity
{
    public string Pincode { get; set; } = "";      // 6 digits
    public string? Area { get; set; }
    public bool IsActive { get; set; } = true;
}

/// <summary>Single-row table: when home pickup is offered and which time slots exist.</summary>
public class PickupSettings : BaseEntity
{
    public bool PickupEnabled { get; set; } = true;
    public bool SameDayEnabled { get; set; } = true;
    /// <summary>Same-day pickup is offered only before this hour (India time, 0-23).</summary>
    public int SameDayCutoffHour { get; set; } = 15;
    public bool NextDayEnabled { get; set; } = true;
    /// <summary>Slots as "HH:mm-HH:mm" separated by "|", e.g. "10:00-13:00|13:00-16:00|16:00-19:00".</summary>
    public string Slots { get; set; } = "10:00-13:00|13:00-16:00|16:00-19:00";
    /// <summary>A same-day slot must start at least this many hours from now.</summary>
    public int MinHoursBeforeSlot { get; set; } = 2;
}

/// <summary>A customer's request to have the phone collected from home. The owner confirms or manages it manually.</summary>
public class PickupBooking : BaseEntity
{
    public int BuybackRequestId { get; set; }
    public BuybackRequest? BuybackRequest { get; set; }
    public string AddressLine { get; set; } = "";
    public string? Landmark { get; set; }
    public string Pincode { get; set; } = "";
    public DateOnly PreferredDate { get; set; }
    public string PreferredSlot { get; set; } = "";   // slot id like "10:00-13:00" (kept as text so later slot edits never change it)
    public PickupStatus Status { get; set; } = PickupStatus.Requested;
    public DateOnly? ConfirmedDate { get; set; }
    public string? ConfirmedSlot { get; set; }
    public string? AdminNote { get; set; }
    public int? ConfirmedByAdminId { get; set; }
    public DateTime? ConfirmedAt { get; set; }

    /// <summary>The agent currently responsible (null = nobody assigned). Name is copied so history stays readable if the account is renamed.</summary>
    public int? AssignedAgentId { get; set; }
    public string? AssignedAgentName { get; set; }
    /// <summary>Who physically collected the phone / bought it from the customer. Set once, when the pickup is completed.</summary>
    /// <summary>When the agent said they reached the customer.</summary>
    public DateTime? ArrivedAt { get; set; }
    public int? CollectedByAdminId { get; set; }
    public string? CollectedByName { get; set; }
    public DateTime? CollectedAt { get; set; }

    public List<PickupAssignment> Assignments { get; set; } = new();
}

/// <summary>One row each time a pickup is given to an agent. Reassigning closes the old row and adds a new one: nothing is overwritten.</summary>
public class PickupAssignment : BaseEntity
{
    public int PickupBookingId { get; set; }
    public PickupBooking? PickupBooking { get; set; }
    public int AgentId { get; set; }
    public AdminUser? Agent { get; set; }
    public string AgentName { get; set; } = "";
    public int AssignedByAdminId { get; set; }
    public string AssignedByName { get; set; } = "";
    public AssignmentStatus Status { get; set; } = AssignmentStatus.Active;
    public DateTime? EndedAt { get; set; }
    public string? Note { get; set; }
}
