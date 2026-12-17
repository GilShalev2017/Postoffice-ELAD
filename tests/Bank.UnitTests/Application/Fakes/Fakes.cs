using Bank.Application.Abstractions;
using Bank.Application.Queries;

namespace Bank.UnitTests.Application.Fakes;

internal sealed class FakeClock : IClock
{
    public DateTimeOffset UtcNow { get; set; } = TestData.Now;
}

internal sealed class FakeAuditLog : IAuditLog
{
    public List<AuditEvent> Events { get; } = [];

    public Task WriteAsync(AuditEvent auditEvent, CancellationToken ct)
    {
        Events.Add(auditEvent);
        return Task.CompletedTask;
    }
}

/// <summary>Only recipient lookup is needed by the application tests.</summary>
internal sealed class FakeQueries(FakeBankStore store) : IBankQueries
{
    public Task<RecipientView?> FindRecipientAsync(string accountNumber, CancellationToken ct)
    {
        var account = store.Accounts.SingleOrDefault(a => a.AccountNumber == accountNumber && a.IsActive && !a.IsSystem);
        var owner = account is null ? null : store.Customers.Single(c => c.Id == account.CustomerId);
        return Task.FromResult(owner is null
            ? null
            : new RecipientView(Bank.Domain.Customers.NameMasking.Mask(owner.DisplayName), account!.Currency));
    }

    public Task<IReadOnlyList<AccountView>> GetAccountsAsync(Guid customerId, CancellationToken ct) => throw new NotSupportedException();
    public Task<AccountView?> GetAccountAsync(Guid customerId, Guid accountId, CancellationToken ct) => throw new NotSupportedException();
    public Task<Page<TransactionView>?> GetTransactionsAsync(Guid customerId, Guid accountId, HistoryFilter filter, string? cursor, int limit, CancellationToken ct) => throw new NotSupportedException();
    public Task<Page<TransferView>> GetTransfersAsync(Guid customerId, TransferListFilter filter, string? cursor, int limit, CancellationToken ct) => throw new NotSupportedException();
    public Task<TransferView?> GetTransferAsync(Guid customerId, Guid transferId, CancellationToken ct) => throw new NotSupportedException();
}
