using System.Data;
using Bank.Application.Abstractions;
using Bank.Domain.Accounts;
using Bank.Domain.Customers;
using Bank.Domain.Ledger;
using Bank.Domain.Transfers;
using Bank.Infrastructure.Persistence.Configurations;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Bank.Infrastructure.Persistence;

/// <summary>EF Core implementation of the write-side port, including the AD3 locking.</summary>
internal sealed class EfBankStore(BankDbContext db) : IBankStore
{
    public Task<Customer?> FindCustomerByExternalIdAsync(string externalId, CancellationToken ct) =>
        db.Customers.AsNoTracking().SingleOrDefaultAsync(c => c.ExternalId == externalId, ct);

    public Task<AccountRef?> FindAccountRefAsync(Guid accountId, CancellationToken ct) =>
        db.Accounts.AsNoTracking()
            .Where(a => a.Id == accountId)
            .Select(a => new AccountRef(a.Id, a.CustomerId, a.AccountNumber, a.Currency, a.Status))
            .SingleOrDefaultAsync(ct);

    public Task<AccountRef?> FindAccountRefByNumberAsync(string accountNumber, CancellationToken ct) =>
        db.Accounts.AsNoTracking()
            .Where(a => a.AccountNumber == accountNumber)
            .Select(a => new AccountRef(a.Id, a.CustomerId, a.AccountNumber, a.Currency, a.Status))
            .SingleOrDefaultAsync(ct);

    public Task<Transfer?> FindTransferByKeyAsync(Guid customerId, Guid idempotencyKey, CancellationToken ct) =>
        db.Transfers.AsNoTracking()
            .SingleOrDefaultAsync(t => t.CustomerId == customerId && t.IdempotencyKey == idempotencyKey, ct);

    public async Task<decimal> SumCompletedThirdPartyAsync(
        Guid customerId, DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken ct) =>
        await db.Transfers
            .Where(t => t.CustomerId == customerId
                        && t.Kind == TransferKind.ThirdParty
                        && t.Status == TransferStatus.Completed
                        && t.CreatedAt >= fromUtc && t.CreatedAt < toUtc)
            .SumAsync(t => (decimal?)t.Amount, ct) ?? 0m;

    public async Task<IReadOnlyList<Account>> LockForTransferAsync(
        Guid customerId, IReadOnlyCollection<Guid> accountIds, CancellationToken ct)
    {
        EnsureInTransaction();

        // 1. Customer row first: serialises this customer's transfers, which protects the
        //    per-customer daily limit even when two different source accounts are used (E4).
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT Id FROM Customers WITH (UPDLOCK, ROWLOCK) WHERE Id = {customerId}", ct);

        // 2. Accounts in one fixed order, so two transfers A->B and B->A cannot deadlock (E5).
        var ordered = accountIds.Distinct().Order().ToArray();
        foreach (var id in ordered)
        {
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT Id FROM Accounts WITH (UPDLOCK, ROWLOCK) WHERE Id = {id}", ct);
        }

        // 3. Load the rows only now, under the locks, so balances are current.
        var accounts = await db.Accounts.AsTracking().Where(a => ordered.Contains(a.Id)).ToListAsync(ct);
        foreach (var account in accounts)
        {
            // An instance tracked before the lock may hold stale values.
            await db.Entry(account).ReloadAsync(ct);
        }

        return accounts;
    }

    public async Task<Account> LockEquityAccountAsync(string currency, CancellationToken ct)
    {
        EnsureInTransaction();

        var equityId = await db.Accounts.AsNoTracking()
            .Where(a => a.Type == AccountType.System && a.Currency == currency)
            .Select(a => (Guid?)a.Id)
            .SingleOrDefaultAsync(ct)
            ?? throw new InvalidOperationException($"No equity account is configured for {currency}.");

        var locked = await LockForTransferAsync(SystemData.SystemCustomerId, [equityId], ct);
        return locked.Single();
    }

    public void Add(Customer customer) => db.Customers.Add(customer);
    public void Add(Account account) => db.Accounts.Add(account);
    public void Add(Transfer transfer) => db.Transfers.Add(transfer);
    public void Add(LedgerEntry entry) => db.LedgerEntries.Add(entry);

    public async Task SaveChangesAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex, TransferConfiguration.IdempotencyIndex))
        {
            throw new DuplicateIdempotencyKeyException(ex);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex, CustomerConfiguration.ExternalIdIndex))
        {
            throw new DuplicateCustomerException(ex);
        }
    }

    public async Task<T> InTransactionAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is not null)
        {
            return await work(ct); // already inside one; join it
        }

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        try
        {
            var result = await work(ct);
            await transaction.CommitAsync(ct);
            return result;
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            db.ChangeTracker.Clear(); // drop half-applied changes so later reads start clean
            throw;
        }
    }

    private void EnsureInTransaction()
    {
        if (db.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Row locks are only held inside a transaction.");
        }
    }

    // 2601 = duplicate key in unique index, 2627 = unique constraint violation.
    private static bool IsUniqueViolation(DbUpdateException ex, string indexName) =>
        ex.InnerException is SqlException { Number: 2601 or 2627 } sql
        && sql.Message.Contains(indexName, StringComparison.OrdinalIgnoreCase);
}
