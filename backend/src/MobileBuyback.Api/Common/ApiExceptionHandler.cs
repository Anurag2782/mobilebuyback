using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace MobileBuyback.Api.Common;

/// <summary>Global error handler: every failure becomes the same JSON shape; unexpected errors never leak details.</summary>
public class ApiExceptionHandler(ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception ex, CancellationToken ct)
    {
        ProblemDetails problem;
        if (ex is ApiException api)
        {
            problem = api.Errors is { Count: > 0 }
                ? new ValidationProblemDetails(api.Errors) { Title = api.Title, Detail = api.Message, Status = api.StatusCode }
                : new ProblemDetails { Title = api.Title, Detail = api.Message, Status = api.StatusCode };
            if (api.Extensions is not null)
                foreach (var kv in api.Extensions) problem.Extensions[kv.Key] = kv.Value;
        }
        else
        {
            // Log the exception type and message only (no request bodies / personal data).
            logger.LogError(ex, "Unhandled error on {Method} {Path}", http.Request.Method, http.Request.Path);
            problem = new ProblemDetails { Title = "Server error", Detail = "Something went wrong. Please try again.", Status = 500 };
        }
        problem.Extensions["traceId"] = http.TraceIdentifier;
        http.Response.StatusCode = problem.Status ?? 500;
        await http.Response.WriteAsJsonAsync(problem, problem.GetType(), options: null, contentType: "application/problem+json", ct);
        return true;
    }
}
