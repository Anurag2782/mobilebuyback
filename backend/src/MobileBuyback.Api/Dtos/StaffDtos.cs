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
public record AgentPickupDto(PickupInfoDto Pickup, int RequestId, string Reference, string CustomerName, string CustomerMobile, string Device);

public class AgentCompleteRequest { [MaxLength(1000)] public string? Note { get; set; } }
