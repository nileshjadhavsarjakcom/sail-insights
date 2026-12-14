using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using SAIL.Insights.Api.Domain;

namespace SAIL.Insights.Api.Services;

/// <summary>Maps domain exceptions to RFC 7807 problem responses.</summary>
public sealed class ApiExceptionHandler(ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        var (status, title) = exception switch
        {
            QueryValidationException => (StatusCodes.Status400BadRequest, exception.Message),
            AccessDeniedException => (StatusCodes.Status403Forbidden, exception.Message),
            UnauthorizedAccessException => (StatusCodes.Status403Forbidden, exception.Message),
            _ => (0, string.Empty),
        };
        if (status == 0)
        {
            logger.LogError(exception, "Unhandled error");
            return false;
        }

        var problem = new ProblemDetails { Status = status, Title = title };
        if (exception is AccessDeniedException { RestrictedKeys.Count: > 0 } denied)
            problem.Extensions["restrictedKeys"] = denied.RestrictedKeys;

        context.Response.StatusCode = status;
        await context.Response.WriteAsJsonAsync(problem, ct);
        return true;
    }
}
