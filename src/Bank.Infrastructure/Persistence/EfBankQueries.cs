using System.Globalization;
using Bank.Application.Queries;
using Bank.Domain.Accounts;
using Bank.Domain.Customers;
using Bank.Domain.Transfers;
using Bank.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;

namespace Bank.Infrastructure.Persistence;

/// <summary>Read-side projections. Every query is filtered by the caller's customer id (FR-51).</summary>
internal sealed class EfBankQueries(BankDbContext db) : IBankQueries
{
    public async Task<IReadOnlyList<AccountView>> GetAccountsAsync(Guid customerId, CancellationToken ct)
    {
        var accounts = await db.Accounts.AsNoTracking()
            .Where(a => a.CustomerId == customerId)
            .OrderBy(a => a.Type).ThenBy(a => a.CreatedAt)
            .ToListAsync(ct);
        return accounts.Select(ToView).ToList();
    }

    public async Task<AccountView?> GetAccountAsync(Guid customerId, Guid accountId, CancellationToken ct)
    {
        var account = await db.Accounts.AsNoTracking()
            .SingleOrDefaultAsync(a => a.Id == accountId && a.CustomerId == customerId, ct);
        return account is null ? null : ToView(account);
    }

    public async Task<Page<TransactionView>?> GetTransactionsAsync(
        Guid customerId, Guid accountId, HistoryFilter filter, string? cursor, int limit, CancellationToken ct)
    {
        var owned = await db.Accounts.AnyAsync(a => a.Id == accountId && a.CustomerId == customerId, ct);
        if (!owned)
        {
            return null;
        }

        var query =
            from e in db.LedgerEntries.AsNoTracking()
            join t in db.Transfers.AsNoTracking() on e.TransferId equals t.Id
            where e.AccountId == accountId
            select new { Entry = e, t.Reference };

        if (filter.FromUtc is { } fromUtc)
        {
            query = query.Where(x => x.Entry.CreatedAt >= fromUtc);
        }

        if (filter.ToUtc is { } toUtc)
        {
            query = query.Where(x => x.Entry.CreatedAt < toUtc);
        }

        if (filter.Direction == Direction.In)
        {
            query = query.Where(x => x.Entry.Amount > 0);
        }
        else if (filter.Direction == Direction.Out)
        {
            query = query.Where(x => x.Entry.Amount < 0);
        }

        if (long.TryParse(cursor, NumberStyles.None, CultureInfo.InvariantCulture, out var afterId))
        {
            query = query.Where(x => x.Entry.Id < afterId);
        }

        var rows = await query.OrderByDescending(x => x.Entry.Id).Take(limit + 1).ToListAsync(ct);
        var items = rows.Take(limit)
            .Select(x => new TransactionView(
                x.Entry.Id, x.Entry.CreatedAt, x.Entry.Description, x.Entry.Amount,
                x.Entry.BalanceAfter, x.Reference, x.Entry.TransferId))
            .ToList();

        var next = rows.Count > limit ? items[^1].Id.ToString(CultureInfo.InvariantCulture) : null;
        return new Page<TransactionView>(items, next);
    }

    public async Task<Page<TransferView>> GetTransfersAsync(
        Guid customerId, TransferListFilter filter, string? cursor, int limit, CancellationToken ct)
    {
        var myAccountIds = db.Accounts.Where(a => a.CustomerId == customerId).Select(a => a.Id);

        // Sent by me (any status) or received by me (completed only, FR-42).
        var query = db.Transfers.AsNoTracking().Where(t =>
            t.CustomerId == customerId
            || (t.Status == TransferStatus.Completed
                && t.DestinationAccountId != null
                && myAccountIds.Contains(t.DestinationAccountId.Value)));

        if (filter.Status is { } status)
        {
            query = query.Where(t => t.Status == status);
        }

        if (filter.FromUtc is { } fromUtc)
        {
            query = query.Where(t => t.CreatedAt >= fromUtc);
        }

        if (filter.ToUtc is { } toUtc)
        {
            query = query.Where(t => t.CreatedAt < toUtc);
        }

        if (long.TryParse(cursor, NumberStyles.None, CultureInfo.InvariantCulture, out var afterSeq))
        {
            query = query.Where(t => EF.Property<long>(t, TransferConfiguration.Sequence) < afterSeq);
        }

        var rows = await query
            .OrderByDescending(t => EF.Property<long>(t, TransferConfiguration.Sequence))
            .Select(t => new { Transfer = t, Seq = EF.Property<long>(t, TransferConfiguration.Sequence) })
            .Take(limit + 1)
            .ToListAsync(ct);

        var page = rows.Take(limit).ToList();
        var views = await MapAsync(customerId, page.Select(r => r.Transfer).ToList(), ct);
        var next = rows.Count > limit ? page[^1].Seq.ToString(CultureInfo.InvariantCulture) : null;
        return new Page<TransferView>(views, next);
    }

    public async Task<TransferView?> GetTransferAsync(Guid customerId, Guid transferId, CancellationToken ct)
    {
        var myAccountIds = db.Accounts.Where(a => a.CustomerId == customerId).Select(a => a.Id);
        var transfer = await db.Transfers.AsNoTracking().SingleOrDefaultAsync(t =>
            t.Id == transferId
            && (t.CustomerId == customerId
                || (t.Status == TransferStatus.Completed
                    && t.DestinationAccountId != null
                    && myAccountIds.Contains(t.DestinationAccountId.Value))),
            ct);

        return transfer is null ? null : (await MapAsync(customerId, [transfer], ct)).Single();
    }

    public async Task<RecipientView?> FindRecipientAsync(string accountNumber, CancellationToken ct)
    {
        var match = await (
                from a in db.Accounts.AsNoTracking()
                join c in db.Customers.AsNoTracking() on a.CustomerId equals c.Id
                where a.AccountNumber == accountNumber
                      && a.Status == AccountStatus.Active
                      && a.Type != AccountType.System
                select new { c.DisplayName, a.Currency })
            .SingleOrDefaultAsync(ct);

        return match is null ? null : new RecipientView(NameMasking.Mask(match.DisplayName), match.Currency);
    }

    private async Task<List<TransferView>> MapAsync(Guid customerId, List<Transfer> transfers, CancellationToken ct)
    {
        var accountIds = transfers.Select(t => t.SourceAccountId)
            .Concat(transfers.Where(t => t.DestinationAccountId != null).Select(t => t.DestinationAccountId!.Value))
            .Distinct().ToList();

        var accounts = await (
                from a in db.Accounts.AsNoTracking()
                join c in db.Customers.AsNoTracking() on a.CustomerId equals c.Id
                where accountIds.Contains(a.Id)
                select new { a.Id, a.CustomerId, a.AccountNumber, c.DisplayName })
            .ToDictionaryAsync(x => x.Id, ct);

        return transfers.Select(t =>
        {
            var source = accounts[t.SourceAccountId];
            var destination = t.DestinationAccountId is { } d ? accounts[d] : null;
            var sentByMe = t.CustomerId == customerId;

            return new TransferView(
                t.Id,
                Direction: sentByMe ? "Sent" : "Received",
                Kind: t.Kind.ToString(),
                Status: t.Status.ToString(),
                RejectionCode: t.RejectionCode?.ToApiCode(),
                t.Amount,
                t.Currency,
                t.Reference,
                SourceAccountId: source.CustomerId == customerId ? source.Id : null,
                SourceMaskedNumber: AccountNumber.Mask(source.AccountNumber),
                DestinationMaskedNumber: destination is null ? null : AccountNumber.Mask(destination.AccountNumber),
                DestinationMaskedName: destination is null ? null : NameMasking.Mask(destination.DisplayName),
                t.CreatedAt,
                t.CompletedAt);
        }).ToList();
    }

    private static AccountView ToView(Account a) => new(
        a.Id, a.AccountNumber, AccountNumber.Mask(a.AccountNumber), a.Type.ToString(), a.Currency, a.Status.ToString(), a.Balance);
}
