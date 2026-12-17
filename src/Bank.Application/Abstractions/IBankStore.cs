using Bank.Domain.Accounts;
using Bank.Domain.Customers;
using Bank.Domain.Ledger;
using Bank.Domain.Transfers;

namespace Bank.Application.Abstractions;

/// <summary>
/// Persistence port for the write side. Implemented with EF Core in Infrastructure,
/// and with an in-memory fake in unit tests.
/// </summary>
public interface IBankStore
{
    Task<Customer?> FindCustomerByExternalIdAsync(string externalId, CancellationToken ct);

    /// <summary>Read-only snapshot, safe to use before locks are taken.</summary>
    Task<AccountRef?> FindAccountRefAsync(Guid accountId, CancellationToken ct);

    /// <summary>Read-only snapshot, safe to use before locks are taken.</summary>
    Task<AccountRef?> FindAccountRefByNumberAsync(string accountNumber, CancellationToken ct);

    Task<Transfer?> FindTransferByKeyAsync(Guid customerId, Guid idempotencyKey, CancellationToken ct);

    /// <summary>Sum of completed third-party transfers sent by the customer in [fromUtc, toUtc).</summary>
    Task<decimal> SumCompletedThirdPartyAsync(
        Guid customerId, DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken ct);

    /// <summary>
    /// AD3: inside a transaction, locks the customer's row, then the accounts in ascending id
    /// order, and returns freshly loaded, tracked accounts. Must be called inside
    /// <see cref="InTransactionAsync{T}"/>.
    /// </summary>
    Task<IReadOnlyList<Account>> LockForTransferAsync(
        Guid customerId, IReadOnlyCollection<Guid> accountIds, CancellationToken ct);

    /// <summary>Locks and returns the bank equity account for the currency, creating it if missing.</summary>
    Task<Account> LockEquityAccountAsync(string currency, CancellationToken ct);

    void Add(Customer customer);
    void Add(Account account);
    void Add(Transfer transfer);
    void Add(LedgerEntry entry);

    /// <summary>
    /// Saves pending changes. Throws <see cref="DuplicateIdempotencyKeyException"/> or
    /// <see cref="DuplicateCustomerException"/> when a unique index is violated.
    /// </summary>
    Task SaveChangesAsync(CancellationToken ct);

    /// <summary>Runs the work in one database transaction; commits on success, rolls back on any exception.</summary>
    Task<T> InTransactionAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken ct);
}

public sealed record AccountRef(
    Guid Id, Guid CustomerId, string AccountNumber, string Currency, AccountStatus Status);

/// <summary>A second request with the same idempotency key committed first (same-key race).</summary>
public sealed class DuplicateIdempotencyKeyException(Exception? inner = null)
    : Exception("A transfer with this idempotency key already exists.", inner);

/// <summary>A parallel first request already created this customer (E12).</summary>
public sealed class DuplicateCustomerException(Exception? inner = null)
    : Exception("The customer already exists.", inner);
