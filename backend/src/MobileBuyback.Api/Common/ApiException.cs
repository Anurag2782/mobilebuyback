namespace MobileBuyback.Api.Common;

/// <summary>
/// A business-rule failure with a safe message for the caller. Turned into a consistent
/// RFC 7807 "problem details" JSON response by ApiExceptionHandler.
/// </summary>
public class ApiException : Exception
{
    public int StatusCode { get; }
    public string Title { get; }
    public IDictionary<string, string[]>? Errors { get; }
    public IDictionary<string, object?>? Extensions { get; }

    public ApiException(int statusCode, string title, string? detail = null,
        IDictionary<string, string[]>? errors = null, IDictionary<string, object?>? extensions = null)
        : base(detail ?? title)
    {
        StatusCode = statusCode; Title = title; Errors = errors; Extensions = extensions;
    }

    public static ApiException NotFound(string what) => new(404, "Not found", $"{what} was not found.");

    public static ApiException Validation(string field, params string[] messages) =>
        new(400, "Validation failed", "One or more validation errors occurred.",
            new Dictionary<string, string[]> { [field] = messages });

    public static ApiException Validation(IDictionary<string, string[]> errors) =>
        new(400, "Validation failed", "One or more validation errors occurred.", errors);
}
