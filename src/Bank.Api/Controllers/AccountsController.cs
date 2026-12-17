using Bank.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace Bank.Api.Controllers;

[Route("api/v1/accounts")]
public sealed class AccountsController(CurrentCustomer me, BankQueries queries, AuditLog audit) : ApiControllerBase
{
    /// <summary>My accounts with balances (FR-10).</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AccountView>>> GetAll(CancellationToken ct) =>
        Ok(await queries.GetAccountsAsync(await me.IdAsync(ct), ct));

    /// <summary>One of my accounts (FR-11).</summary>
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct) =>
        await queries.GetAccountAsync(await me.IdAsync(ct), id, ct) is { } account
            ? Ok(account)
            : await NotFoundAuditedAsync(audit, "Account", id, ct);

    /// <summary>Ledger history, newest first, cursor-paged (FR-20 to FR-22).</summary>
    [HttpGet("{id:guid}/transactions")]
    public async Task<IActionResult> GetTransactions(
        Guid id,
        [FromQuery(Name = "from")] DateTimeOffset? fromUtc,
        [FromQuery(Name = "to")] DateTimeOffset? toUtc,
        [FromQuery] Direction? direction,
        [FromQuery] string? cursor,
        [FromQuery] int? limit,
        CancellationToken ct)
    {
        if (InvalidLimit(limit) is { } bad)
        {
            return bad;
        }

        var page = await queries.GetTransactionsAsync(
            await me.IdAsync(ct), id, new HistoryFilter(fromUtc, toUtc, direction), cursor, limit ?? DefaultPageSize, ct);

        return page is null ? await NotFoundAuditedAsync(audit, "Account", id, ct) : Ok(page);
    }
}
