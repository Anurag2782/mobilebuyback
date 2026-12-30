using System.ComponentModel.DataAnnotations;
using MobileBuyback.Api.Domain.Enums;

namespace MobileBuyback.Api.Dtos;

// ----- admin: managing pickup agents -----
public record StaffDto(int Id, string Email, string DisplayName, string? Phone, StaffRole Role, bool IsActive, DateTime? LastLoginAt, int OpenPickups);

public class CreateAgentRequest
{
    [Required, StringLength(100, MinimumLength = 2)] public string DisplayName { get; set; } = "";
    [Required, MaxLength(200)] public string Email { get; set; } = "";
    [MaxLength(20)] public string? Phone { get; set; }
    [Required, MaxLength(100)] public string Password { get; set; } = "";
}

public class UpdateAgentRequest
{
    [Required, StringLength(100, MinimumLength = 2)] public string DisplayName { get; set; } = "";
    [MaxLength(20)] public string? Phone { get; set; }
    public bool IsActive { get; set; }
}

public class ResetAgentPasswordRequest { [Required, MaxLength(100)] public string Password { get; set; } = ""; }

// ----- admin: giving a pickup to an agent -----
public class AssignPickupRequest
{
    [Range(1, int.MaxValue)] public int AgentId { get; set; }
    [MaxLength(500)] public string? Note { get; set; }
}

public record PickupAssignmentDto(int Id, int AgentId, string AgentName, string AssignedByName, AssignmentStatus Status, DateTime AssignedAt, DateTime? EndedAt, string? Note);

// ----- agent: own pickups only -----
/// <summary>CollectBlockedReason: why "Mark phone collected" is not allowed right now (null = allowed).</summary>
public record AgentPickupDto(PickupInfoDto Pickup, int RequestId, string Reference, string CustomerName, string CustomerMobile, string Device,
    RequestStatus RequestStatus, bool InspectionDone, string? CollectBlockedReason, bool Arrived);

public class AgentCompleteRequest { [MaxLength(1000)] public string? Note { get; set; } }

/// <summary>What the agent sees while buying the phone at the door. Money fields are empty when the owner has switched agent buying off.</summary>
public record AgentSaleDto(int RequestId, string Reference, RequestStatus Status, bool CanBuy,
    decimal EstimatedAmount, decimal? InspectedAmount, bool InspectionCompleted,
    decimal? FinalOfferAmount, string? FinalOfferReason, decimal? MaxOffer,
    decimal TotalPaid, IReadOnlyList<PaymentDto> Payments, IReadOnlyList<RequestStatus> AllowedStatuses,
    string? BillNumber, bool BillEmailed, string? BillEmailError, string? CustomerEmail, bool CanReopen, DateTime? ReopenUntil);
