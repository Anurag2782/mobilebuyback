using MobileBuyback.Api.Domain.Enums;

namespace MobileBuyback.Api.Dtos;

public record StaffProfileDto(int Id, string Name, string Role, string? StaffCode, string? Photo);
public class SaveStaffProfileRequest { public string? Name { get; set; } public string? StaffCode { get; set; } }
public record OtpSettingDto(bool Required, string Channel);
public class SaveOtpSettingRequest { public bool Required { get; set; } }
public record OtpSentDto(string Channel, string SentTo);
public class VerifyOtpRequest { public string? Code { get; set; } }
public record SaleChecksDto(bool OtpRequired, bool ArrivalVerified, bool PaymentVerified, bool IdComplete, IReadOnlyList<string> MissingId);
public record PayeeDto(PaymentMethod? Method, string? Name, string? UpiId, string? AccountNumber, string? Ifsc, decimal Remaining, string? UpiLink);
public class SavePayeeRequest
{
    [System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter))]
    public PaymentMethod Method { get; set; }
    public string? Name { get; set; }
    public string? UpiId { get; set; }
    public string? AccountNumber { get; set; }
    public string? Ifsc { get; set; }
}

public record ReportAnswerDto(string Question, string Answer);
public record CustomerReportDto(string Reference, DateTime CreatedAt, string Device, string CustomerName, string? Mobile, string? Email, string City, string? Imei,
    IReadOnlyList<ReportAnswerDto> Answers, decimal Estimate, int PhotoCount, string? PickupAddress, string? Payment);
public class ReportLookupRequest { public string? Reference { get; set; } public string? Mobile { get; set; } }
public class SaveImeiRequest { public string? Imei { get; set; } }
public record ImeiDto(string? Imei);
public class CloseLeadRequest { public RequestStatus Status { get; set; } public string? Reason { get; set; } }
public class EnquiryRequest
{
    public string? Type { get; set; }
    public string? Name { get; set; }
    public string? Mobile { get; set; }
    public string? Email { get; set; }
    public string? City { get; set; }
    public string? Message { get; set; }
}
public record EnquiryDto(int Id, string Type, string Name, string Mobile, string? Email, string City, string Message, DateTime CreatedAt, bool Handled);
