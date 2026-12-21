using System.ComponentModel.DataAnnotations;
using MobileBuyback.Api.Domain.Enums;
using MobileBuyback.Api.Valuation;

namespace MobileBuyback.Api.Dtos;

public class LoginRequest
{
    [Required, MaxLength(200)] public string Email { get; set; } = "";
    [Required, MaxLength(200)] public string Password { get; set; } = "";
}

public record LoginResponse(string Token, DateTime ExpiresAtUtc, string Email, string DisplayName, StaffRole Role);
public record AdminProfile(int Id, string Email, string DisplayName, StaffRole Role);

public class ChangePasswordRequest
{
    [Required, MaxLength(200)] public string CurrentPassword { get; set; } = "";
    [Required, MaxLength(200)] public string NewPassword { get; set; } = "";
}

public record DashboardCounts(int Total, int New, int UnderReview, int OfferMade, int Accepted, int Completed, int Rejected, int Cancelled, int PendingPickups);

public record RequestListItemDto(
    int Id, string Reference, string CustomerName, string CustomerMobile, string City, string Device,
    decimal EstimatedAmount, decimal? FinalOfferAmount, RequestStatus Status, QuoteOutcome Outcome, int PhotoCount, DateTime CreatedAt, bool HasPickup);

public record DashboardResponse(DashboardCounts Counts, IReadOnlyList<RequestListItemDto> Recent);

public record PhotoDto(int Id, string OriginalFileName, string ContentType, long SizeBytes);
public record StatusHistoryDto(RequestStatus? FromStatus, RequestStatus ToStatus, string? Note, int? ChangedByAdminId, DateTime At);
public record PaymentDto(int Id, decimal Amount, PaymentMethod Method, string? PaymentReference, DateTime PaidAt, string? Notes);

public record RequestDetailDto(
    int Id, string Reference, RequestStatus Status, string CustomerName, string CustomerMobile, string City,
    DateTime CreatedAt, DateTime ConsentAcceptedAt, string ConsentVersion,
    decimal EstimatedAmount, decimal? FinalOfferAmount, string? FinalOfferReason, DateTime? FinalOfferAt,
    string? InternalNotes, SnapshotView Quote,
    IReadOnlyList<PhotoDto> Photos, IReadOnlyList<StatusHistoryDto> History, IReadOnlyList<PaymentDto> Payments,
    decimal TotalPaid, IReadOnlyList<RequestStatus> AllowedStatuses, PickupInfoDto? Pickup, string? CustomerEmail, decimal? InspectedAmount, bool CanReopen);

public class UpdateNotesRequest
{
    [MaxLength(4000)] public string? Notes { get; set; }
}

public class SetOfferRequest
{
    [Range(0.01, 10000000)] public decimal Amount { get; set; }
    [MaxLength(1000)] public string? Reason { get; set; }
}

public class ChangeStatusRequest
{
    public RequestStatus Status { get; set; }
    [MaxLength(1000)] public string? Note { get; set; }
}

public class AddPaymentRequest
{
    [Range(0.01, 10000000)] public decimal Amount { get; set; }
    public PaymentMethod Method { get; set; }
    [MaxLength(100)] public string? PaymentReference { get; set; }
    public DateTime? PaidAt { get; set; }
    [MaxLength(1000)] public string? Notes { get; set; }
}

public class ReopenRequest { [System.ComponentModel.DataAnnotations.Required, System.ComponentModel.DataAnnotations.MaxLength(500)] public string Reason { get; set; } = ""; }
