namespace MobileBuyback.Api.Domain.Entities;

/// <summary>A "Become a Partner" or "Internship" form sent from the website.</summary>
public class Enquiry : BaseEntity
{
    public string Type { get; set; } = "";
    public string Name { get; set; } = "";
    public string Mobile { get; set; } = "";
    public string? Email { get; set; }
    public string City { get; set; } = "";
    public string Message { get; set; } = "";
    public DateTime? HandledAt { get; set; }
}
