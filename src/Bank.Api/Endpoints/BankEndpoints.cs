using Bank.Api.Infrastructure;
using Bank.Application.Abstractions;
using Bank.Application.Queries;
using Bank.Application.Transfers;
using Bank.Domain.Transfers;
using Microsoft.AspNetCore.Mvc;

namespace Bank.Api.Endpoints;

/// <summary>The 9 endpoints under /api/v1 (architecture section 6). /health is mapped in Program.</summary>
public static class BankEndpoints
{
    private const int DefaultPageSize = 20;
    private const int MaxPageSize = 100;

    public static void MapBankEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api/v1");

        api.MapGet("/me", async (CurrentCustomer me, CancellationToken ct) =>
        {
            var customer = await me.GetAsync(ct);
            return Results.Ok(new MeResponse(customer.Id, customer.DisplayName));
        });

        api.MapGet("/accounts", async (CurrentCustomer me, IBankQueries queries, CancellationToken ct) =>
            Results.Ok(await queries.GetAccountsAsync(await me.IdAsync(ct), ct)));

        api.MapGet("/accounts/{id:guid}", async (Guid id, CurrentCustomer me, IBankQueries queries, IAuditLog audit, CancellationToken ct) =>
            await queries.GetAccountAsync(await me.IdAsync(ct), id, ct) is { } account
                ? Results.Ok(account)
                : await NotFoundAsync(audit, "Account", id, ct));

        api.MapGet("/accounts/{id:guid}/transactions", async (
            Guid id, [FromQuery(Name = "from")] DateTimeOffset? fromUtc, [FromQuery(Name = "to")] DateTimeOffset? toUtc, Direction? direction, string? cursor, int? limit,
            CurrentCustomer me, IBankQueries queries, IAuditLog audit, CancellationToken ct) =>
        {
            if (InvalidLimit(limit) is { } bad)
            {
                return bad;
            }

            var page = await queries.GetTransactionsAsync(
                await me.IdAsync(ct), id, new HistoryFilter(fromUtc, toUtc, direction), cursor, limit ?? DefaultPageSize, ct);
            return page is null ? await NotFoundAsync(audit, "Account", id, ct) : Results.Ok(page);
        });

        api.MapGet("/recipients/lookup", async (
            string? accountNumber, CurrentCustomer me, RecipientLookupService lookup, CancellationToken ct) =>
        {
            await me.GetAsync(ct);
            return await lookup.LookupAsync(accountNumber, ct) switch
            {
                RecipientLookupResult.Found found => (IResult)Results.Ok(found.Recipient),
                RecipientLookupResult.Invalid => Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["accountNumber"] = ["Account number is not valid. Check the digits."],
                }),
                _ => Results.Problem(statusCode: 404, title: "Account not found or not eligible."),
            };
        }).RequireRateLimiting(RateLimitPolicies.Lookup);

        api.MapGet("/transfers/limits", async (CurrentCustomer me, TransferLimitsService limits, CancellationToken ct) =>
            Results.Ok(await limits.GetAsync(await me.IdAsync(ct), ct)));

        api.MapPost("/transfers", async (
            [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
            CreateTransferRequest body,
            CurrentCustomer me, TransferService transfers, IBankQueries queries, CancellationToken ct) =>
        {
            var customerId = await me.IdAsync(ct);
            var command = new CreateTransferCommand(
                Guid.TryParse(idempotencyKey, out var key) ? key : Guid.Empty,
                body.SourceAccountId,
                body.DestinationAccountNumber ?? string.Empty,
                body.Amount,
                body.Currency ?? string.Empty,
                body.Reference);

            return await transfers.CreateAsync(customerId, command, ct) switch
            {
                // 201 for Completed and Rejected alike; a replay returns the stored transfer (AD4).
                CreateTransferResult.Created created =>
                    (IResult)Results.Created($"/api/v1/transfers/{created.TransferId}", await queries.GetTransferAsync(customerId, created.TransferId, ct)),
                CreateTransferResult.Invalid invalid => Results.ValidationProblem(invalid.Errors),
                CreateTransferResult.IdempotencyKeyReused => Results.Problem(
                    statusCode: 422,
                    title: "Idempotency key already used with a different request.",
                    extensions: new Dictionary<string, object?> { ["code"] = "IDEMPOTENCY_KEY_REUSED" }),
                _ => Results.Problem(statusCode: 404, title: "Source account not found."),
            };
        }).RequireRateLimiting(RateLimitPolicies.Transfer);

        api.MapGet("/transfers", async (
            TransferStatus? status, [FromQuery(Name = "from")] DateTimeOffset? fromUtc, [FromQuery(Name = "to")] DateTimeOffset? toUtc, string? cursor, int? limit,
            CurrentCustomer me, IBankQueries queries, CancellationToken ct) =>
            InvalidLimit(limit) ?? Results.Ok(await queries.GetTransfersAsync(
                await me.IdAsync(ct), new TransferListFilter(status, fromUtc, toUtc), cursor, limit ?? DefaultPageSize, ct)));

        api.MapGet("/transfers/{id:guid}", async (Guid id, CurrentCustomer me, IBankQueries queries, IAuditLog audit, CancellationToken ct) =>
            await queries.GetTransferAsync(await me.IdAsync(ct), id, ct) is { } transfer
                ? Results.Ok(transfer)
                : await NotFoundAsync(audit, "Transfer", id, ct));
    }

    /// <summary>404 for missing and foreign resources alike, so existence is never confirmed (D10).</summary>
    private static async Task<IResult> NotFoundAsync(IAuditLog audit, string resource, Guid id, CancellationToken ct)
    {
        await audit.WriteAsync(new AuditEvent(AuditEventTypes.AccessDenied, "NotFound", new { Resource = resource, Id = id }), ct);
        return Results.Problem(statusCode: 404, title: $"{resource} not found.");
    }

    private static IResult? InvalidLimit(int? limit) =>
        limit is null or (>= 1 and <= MaxPageSize)
            ? null
            : Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["limit"] = [$"limit must be between 1 and {MaxPageSize}."],
            });
}

public sealed record MeResponse(Guid Id, string DisplayName);

public sealed record CreateTransferRequest(
    Guid SourceAccountId, string? DestinationAccountNumber, decimal Amount, string? Currency, string? Reference);
