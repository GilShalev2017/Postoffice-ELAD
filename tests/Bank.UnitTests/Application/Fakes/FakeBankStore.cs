using Bank.Application.Abstractions;
using Bank.Domain.Accounts;
using Bank.Domain.Customers;
using Bank.Domain.Ledger;
using Bank.Domain.Transfers;

namespace Bank.UnitTests.Application.Fakes;

/// <summary>
/// In-memory store. Added objects stay pending until SaveChanges and are discarded when a
/// transaction fails, which is enough to test the use-case logic. Real locking and
/// concurrency are covered by the integration tests against SQL Server.
/// </summary>
internal sealed class FakeBankStore : IBankStore
{
    private readonly List<object> _pending = [];

    public List<Customer> Customers { get; } = [];
    public List<Account> Accounts { get; } = [];
    public List<Transfer> Transfers { get; } = [];
    public List<LedgerEntry> Ledger { get; } = [];
    public List<(Guid CustomerId, Guid[] AccountIds)> Locks { get; } = [];

    /// <summary>Runs just before a save; lets a test simulate a competing request committing first.</summary>
    public Action? OnBeforeSave { get; set; }

    public Customer AddCustomer(string name = "Dan Levi")
    {
        var customer = Customer.Register(Guid.NewGuid().ToString(), name, TestData.Now);
        Customers.Add(customer);
        return customer;
    }

    public Account AddAccount(Guid customerId, decimal balance = 0m, string currency = "ILS")
    {
        var account = TestData.NewAccount(customerId, balance, currency);
        Accounts.Add(account);
        return account;
    }

    public Task<Customer?> FindCustomerByExternalIdAsync(string externalId, CancellationToken ct) =>
        Task.FromResult(Customers.SingleOrDefault(c => c.ExternalId == externalId));

    public Task<AccountRef?> FindAccountRefAsync(Guid accountId, CancellationToken ct) =>
        Task.FromResult(Accounts.Where(a => a.Id == accountId).Select(ToRef).SingleOrDefault());

    public Task<AccountRef?> FindAccountRefByNumberAsync(string accountNumber, CancellationToken ct) =>
        Task.FromResult(Accounts.Where(a => a.AccountNumber == accountNumber).Select(ToRef).SingleOrDefault());

    public Task<Transfer?> FindTransferByKeyAsync(Guid customerId, Guid idempotencyKey, CancellationToken ct) =>
        Task.FromResult(Transfers.SingleOrDefault(t => t.CustomerId == customerId && t.IdempotencyKey == idempotencyKey));

    public Task<decimal> SumCompletedThirdPartyAsync(Guid customerId, DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken ct) =>
        Task.FromResult(Transfers
            .Where(t => t.CustomerId == customerId
                        && t.Kind == TransferKind.ThirdParty
                        && t.Status == TransferStatus.Completed
                        && t.CreatedAt >= fromUtc && t.CreatedAt < toUtc)
            .Sum(t => t.Amount));

    public Task<IReadOnlyList<Account>> LockForTransferAsync(Guid customerId, IReadOnlyCollection<Guid> accountIds, CancellationToken ct)
    {
        var ids = accountIds.Distinct().Order().ToArray();
        Locks.Add((customerId, ids));
        IReadOnlyList<Account> locked = Accounts.Where(a => ids.Contains(a.Id)).ToList();
        return Task.FromResult(locked);
    }

    public Task<Account> LockEquityAccountAsync(string currency, CancellationToken ct)
    {
        var equity = Accounts.SingleOrDefault(a => a.IsSystem && a.Currency == currency);
        if (equity is null)
        {
            var system = Customer.Register("system", "Bank", TestData.Now, isSystem: true);
            Customers.Add(system);
            equity = Account.Open(system.Id, AccountType.System, currency, AccountNumber.Generate(), TestData.Now);
            Accounts.Add(equity);
        }

        return Task.FromResult(equity);
    }

    public void Add(Customer customer) => _pending.Add(customer);
    public void Add(Account account) => _pending.Add(account);
    public void Add(Transfer transfer) => _pending.Add(transfer);
    public void Add(LedgerEntry entry) => _pending.Add(entry);

    public Task SaveChangesAsync(CancellationToken ct)
    {
        OnBeforeSave?.Invoke();

        foreach (var item in _pending)
        {
            switch (item)
            {
                case Customer c when Customers.Any(x => x.ExternalId == c.ExternalId):
                    throw new DuplicateCustomerException();
                case Transfer t when Transfers.Any(x => x.CustomerId == t.CustomerId && x.IdempotencyKey == t.IdempotencyKey):
                    throw new DuplicateIdempotencyKeyException();
            }
        }

        foreach (var item in _pending)
        {
            switch (item)
            {
                case Customer c: Customers.Add(c); break;
                case Account a: Accounts.Add(a); break;
                case Transfer t: Transfers.Add(t); break;
                case LedgerEntry e: Ledger.Add(e); break;
            }
        }

        _pending.Clear();
        return Task.CompletedTask;
    }

    public async Task<T> InTransactionAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken ct)
    {
        try
        {
            return await work(ct);
        }
        catch
        {
            _pending.Clear(); // rollback
            throw;
        }
    }

    private static AccountRef ToRef(Account a) => new(a.Id, a.CustomerId, a.AccountNumber, a.Currency, a.Status);
}
