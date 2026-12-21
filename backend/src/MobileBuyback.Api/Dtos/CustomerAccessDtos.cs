using System.ComponentModel.DataAnnotations;
using MobileBuyback.Api.Domain.Enums;

namespace MobileBuyback.Api.Dtos;

// ----- bill (purchase bill / buyback receipt) -----
public record InvoiceLineDto(string Label, string Value);
public record InvoicePaymentDto(DateTime PaidAt, string Method, string? Reference, decimal Amount);

public record InvoiceViewDto(
    string DocumentTitle, string ShopName, string ShopAddress, string ShopPhone, string? ShopGstin,
    string Number, DateTime IssuedAt, string Reference, string CustomerName, string CustomerMobile, string? CustomerEmail, string City,
    string Device, IReadOnlyList<InvoiceLineDto> Condition, decimal Amount, IReadOnlyList<InvoicePaymentDto> Payments,
    string? CollectedBy, DateTime? CollectedAt, string Declaration, string? IdProof);

public record InvoiceAdminDto(bool Issued, string? Number, DateTime? IssuedAt, decimal? Amount, string? CustomerEmail,
    DateTime? EmailedAt, string? EmailedTo, string? EmailError, InvoiceViewDto? Invoice);

public class SendInvoiceRequest { [MaxLength(200)] public string? Email { get; set; } }

public class InvoiceLookupRequest
{
    [Required, MaxLength(30)] public string Reference { get; set; } = "";
    [Required, MaxLength(20)] public string Mobile { get; set; } = "";
}

// ----- forgotten reference number -----
public class RecoverStartRequest { [Required, MaxLength(20)] public string Mobile { get; set; } = ""; }
public class RecoverVerifyRequest
{
    [Required, MaxLength(20)] public string Mobile { get; set; } = "";
    [Required, StringLength(6, MinimumLength = 6)] public string Code { get; set; } = "";
}
public record RecoverStartResponse(string Message);
public record RecoveredRequestDto(string Reference, string Device, RequestStatus Status, DateTime CreatedAt, bool HasBill);
public record RecoverVerifyResponse(string Mobile, IReadOnlyList<RecoveredRequestDto> Requests);

// ----- email check (owner) -----
public class SendTestEmailRequest { [Required, MaxLength(200)] public string To { get; set; } = ""; }
/// <summary>Never contains the password.</summary>
public record EmailTestResultDto(bool Configured, bool Sent, string? Error, string Host, int Port, bool UseSsl, string? PublicBaseUrl);
