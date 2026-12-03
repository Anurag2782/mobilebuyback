namespace MobileBuyback.Api.Domain.Entities;

/// <summary>Common columns. CreatedAt/UpdatedAt are filled automatically in AppDbContext.</summary>
public abstract class BaseEntity
{
    public int Id { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
