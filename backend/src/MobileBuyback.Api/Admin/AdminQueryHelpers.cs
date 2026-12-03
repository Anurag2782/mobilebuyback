namespace MobileBuyback.Api.Admin;

/// <summary>What the admin typed in the search box, split into the two things we can match.</summary>
public record SearchTerm(string ReferenceText, string Digits, bool IsEmpty)
{
    public static SearchTerm Parse(string? input)
    {
        var t = (input ?? "").Trim();
        if (t.Length == 0) return new SearchTerm("", "", true);
        // References are upper-case letters/digits; mobile numbers are matched on digits only (spaces, +91, dashes ignored).
        return new SearchTerm(t.ToUpperInvariant(), new string(t.Where(char.IsDigit).ToArray()), false);
    }
}

public record PageRequest(int Page, int PageSize)
{
    public const int MaxPageSize = 50;
    public const int DefaultPageSize = 20;
    public int Skip => (Page - 1) * PageSize;

    public static PageRequest Normalize(int? page, int? pageSize) =>
        new(Math.Max(1, page ?? 1), Math.Clamp(pageSize ?? DefaultPageSize, 1, MaxPageSize));
}

public record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => TotalCount == 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
}
