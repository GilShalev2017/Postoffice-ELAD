using Bank.Api.Domain;
using Bank.Api.Services;
using Bank.Api.Web;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Bank.Api.Controllers;

[Route("api/v1/transfers")]
public sealed class TransfersController(
    CurrentCustomer me, TransferService transfers, BankQueries queries, AuditLog audit) : ApiControllerBase
{
    /// <summary>Remaining third-party limit for today (FR-37).</summary>
    [HttpGet("limits")]
    public async Task<ActionResult<LimitsView>> GetLimits(CancellationToken ct) =>
        await transfers.GetLimitsAsync(await me.IdAsync(ct), ct);

    /// <summary>
    /// Creates a transfer (FR-30 to FR-36). 201 for Completed and Rejected alike; a replay with the
    /// same Idempotency-Key returns the stored transfer. 400 malformed, 404 foreign source, 422 key reused (AD4).
    /// </summary>
    [HttpPost]
    [EnableRateLimiting(RateLimitPolicies.Transfer)]
    [ProducesResponseType<TransferView>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        [FromBody] CreateTransferRequest body,
        CancellationToken ct)
    {
        var customerId = await me.IdAsync(ct);
        var command = new CreateTransferCommand(
            Guid.TryParse(idempotencyKey, out var key) ? key : Guid.Empty,
            body.SourceAccountId,
            body.DestinationAccountNumber ?? string.Empty,
            body.Amount,
            body.Currency ?? string.Empty,
            body.Reference);

        switch (await transfers.CreateAsync(customerId, command, ct))
        {
            case CreateTransferResult.Created created:
                var view = await queries.GetTransferAsync(customerId, created.TransferId, ct);
                return Created($"/api/v1/transfers/{created.TransferId}", view);

            case CreateTransferResult.Invalid invalid:
                return ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]>(invalid.Errors)));

            case CreateTransferResult.IdempotencyKeyReused:
                var problem = new ProblemDetails
                {
                    Status = StatusCodes.Status422UnprocessableEntity,
                    Title = "Idempotency key already used with a different request.",
                };
                problem.Extensions["code"] = "IDEMPOTENCY_KEY_REUSED";
                return UnprocessableEntity(problem);

            default:
                return Problem(statusCode: StatusCodes.Status404NotFound, title: "Source account not found.");
        }
    }

    /// <summary>Transfers I sent and completed transfers I received (FR-40).</summary>
    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] TransferStatus? status,
        [FromQuery(Name = "from")] DateTimeOffset? fromUtc,
        [FromQuery(Name = "to")] DateTimeOffset? toUtc,
        [FromQuery] string? cursor,
        [FromQuery] int? limit,
        CancellationToken ct) =>
        InvalidLimit(limit) ?? Ok(await queries.GetTransfersAsync(
            await me.IdAsync(ct), new TransferListFilter(status, fromUtc, toUtc), cursor, limit ?? DefaultPageSize, ct));

    /// <summary>Transfer details and status (FR-41).</summary>
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct) =>
        await queries.GetTransferAsync(await me.IdAsync(ct), id, ct) is { } transfer
            ? Ok(transfer)
            : await NotFoundAuditedAsync(audit, "Transfer", id, ct);
}
