using System.Data;
using Bank.Api.Domain;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Bank.Api.Data;

/// <summary>
/// The database: tables, transactions and the row locking that prevents double spending (AD3).
/// Table layouts live in Data/Configurations.
/// </summary>
public sealed class BankDbContext(DbContextOptions<BankDbContext> options) : DbContext(options)
{
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<Transfer> Transfers => Set<Transfer>();
    public DbSet<LedgerEntry> LedgerEntries => Set<LedgerEntry>();
    public DbSet<AuditEventRecord> AuditEvents => Set<AuditEventRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(BankDbContext).Assembly);

    /// <summary>Runs the work in one transaction; commits on success, rolls back on any exception.</summary>
    public async Task<T> InTransactionAsync<T>(Func<Task<T>> work, CancellationToken ct)
    {
        if (Database.CurrentTransaction is not null)
        {
            return await work(); // already inside one; join it
        }

        await using var transaction = await Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        try
        {
            var result = await work();
            await transaction.CommitAsync(ct);
            return result;
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            ChangeTracker.Clear(); // drop half-applied changes so later reads start clean
            throw;
        }
    }

    /// <summary>
    /// Locks the customer's row, then the accounts in ascending id order, and only then loads
    /// the accounts, so balances are current. Call inside <see cref="InTransactionAsync{T}"/>.
    /// </summary>
    public async Task<IReadOnlyList<Account>> LockForTransferAsync(
        Guid customerId, IReadOnlyCollection<Guid> accountIds, CancellationToken ct)
    {
        if (Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Row locks are only held inside a transaction.");
        }

        // 1. Customer row first: serialises this customer's transfers, which protects the
        //    per-customer daily limit even across two source accounts (E4).
        await Database.ExecuteSqlInterpolatedAsync(
            $"SELECT Id FROM Customers WITH (UPDLOCK, ROWLOCK) WHERE Id = {customerId}", ct);

        // 2. Accounts in one fixed order, so A->B and B->A cannot deadlock (E5).
        var ordered = accountIds.Distinct().Order().ToArray();
        foreach (var id in ordered)
        {
            await Database.ExecuteSqlInterpolatedAsync(
                $"SELECT Id FROM Accounts WITH (UPDLOCK, ROWLOCK) WHERE Id = {id}", ct);
        }

        // 3. Load under the locks. Reload in case an instance was tracked before the lock.
        var accounts = await Accounts.AsTracking().Where(a => ordered.Contains(a.Id)).ToListAsync(ct);
        foreach (var account in accounts)
        {
            await Entry(account).ReloadAsync(ct);
        }

        return accounts;
    }

    /// <summary>Locks and returns the bank equity account that funds opening deposits.</summary>
    public async Task<Account> LockEquityAccountAsync(string currency, CancellationToken ct)
    {
        var equityId = await Accounts.AsNoTracking()
            .Where(a => a.Type == AccountType.System && a.Currency == currency)
            .Select(a => (Guid?)a.Id)
            .SingleOrDefaultAsync(ct)
            ?? throw new InvalidOperationException($"No equity account is configured for {currency}.");

        return (await LockForTransferAsync(SystemData.SystemCustomerId, [equityId], ct)).Single();
    }

    /// <summary>True when the save failed on the named unique index (SQL errors 2601 / 2627).</summary>
    public static bool IsUniqueViolation(DbUpdateException ex, string indexName) =>
        ex.InnerException is SqlException { Number: 2601 or 2627 } sql
        && sql.Message.Contains(indexName, StringComparison.OrdinalIgnoreCase);
}
