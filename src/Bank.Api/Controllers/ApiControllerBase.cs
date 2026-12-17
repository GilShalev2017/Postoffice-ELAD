using Bank.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace Bank.Api.Controllers;

/// <summary>Shared helpers for the /api/v1 controllers.</summary>
[ApiController]
[Produces("application/json")]
public abstract class ApiControllerBase : ControllerBase
{
    protected const int DefaultPageSize = 20;
    private const int MaxPageSize = 100;

    /// <summary>404 for missing and foreign resources alike, so existence is never confirmed (D10).</summary>
    protected async Task<IActionResult> NotFoundAuditedAsync(AuditLog audit, string resource, Guid id, CancellationToken ct)
    {
        await audit.WriteAsync(AuditEventTypes.AccessDenied, "NotFound", new { Resource = resource, Id = id }, ct);
        return Problem(statusCode: StatusCodes.Status404NotFound, title: $"{resource} not found.");
    }

    protected IActionResult? InvalidLimit(int? limit) =>
        limit is null or (>= 1 and <= MaxPageSize)
            ? null
            : ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]>
            {
                ["limit"] = [$"limit must be between 1 and {MaxPageSize}."],
            }));
}
