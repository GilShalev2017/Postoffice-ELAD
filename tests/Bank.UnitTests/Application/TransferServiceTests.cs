using Bank.Application;
using Bank.Application.Abstractions;
using Bank.Application.Transfers;
using Bank.Domain.Transfers;
using Bank.UnitTests.Application.Fakes;

namespace Bank.UnitTests.Application;

public class TransferServiceTests
{
    private readonly FakeBankStore _store = new();
    private readonly FakeAuditLog _audit = new();
    private readonly TransferService _service;

    public TransferServiceTests() =>
        _service = new TransferService(_store, _audit, new FakeClock(), new BankOptions());

    private static CreateTransferCommand Command(
        Guid source, string destinationNumber, decimal amount, Guid? key = null, string? reference = "Rent") =>
        new(key ?? Guid.NewGuid(), source, destinationNumber, amount, "ILS", reference);

    private Transfer StoredTransfer(CreateTransferResult result) =>
        _store.Transfers.Single(t => t.Id == Assert.IsType<CreateTransferResult.Created>(result).TransferId);

    [Fact]
    public async Task Completed_transfer_moves_money_and_writes_ledger()
    {
        var sender = _store.AddCustomer();
        var source = _store.AddAccount(sender.Id, balance: 1_000m);
        var destination = _store.AddAccount(_store.AddCustomer("Noa Cohen").Id);

        var result = await _service.CreateAsync(sender.Id, Command(source.Id, destination.AccountNumber, 300m), default);

        var transfer = StoredTransfer(result);
        Assert.Equal(TransferStatus.Completed, transfer.Status);
        Assert.Equal(TransferKind.ThirdParty, transfer.Kind);
        Assert.Equal(700m, source.Balance);
        Assert.Equal(300m, destination.Balance);
        Assert.Equal(2, _store.Ledger.Count(e => e.TransferId == transfer.Id));
        Assert.Contains(_audit.Events, e => e.EventType == AuditEventTypes.TransferAttempt && e.Outcome == "Completed");
    }

    [Fact]
    public async Task Insufficient_funds_is_stored_as_rejected_and_moves_nothing()
    {
        var sender = _store.AddCustomer();
        var source = _store.AddAccount(sender.Id, balance: 1_000m);
        var destination = _store.AddAccount(sender.Id);

        var result = await _service.CreateAsync(sender.Id, Command(source.Id, destination.AccountNumber, 1_500m), default);

        var transfer = StoredTransfer(result);
        Assert.Equal(TransferStatus.Rejected, transfer.Status);
        Assert.Equal(RejectionCode.InsufficientFunds, transfer.RejectionCode);
        Assert.Equal(1_000m, source.Balance);
        Assert.DoesNotContain(_store.Ledger, e => e.TransferId == transfer.Id);
    }

    [Fact]
    public async Task Unknown_recipient_is_stored_as_rejected()
    {
        var sender = _store.AddCustomer();
        var source = _store.AddAccount(sender.Id, balance: 100m);
        var unknownButWellFormed = Bank.Domain.Accounts.AccountNumber.Generate();

        var result = await _service.CreateAsync(sender.Id, Command(source.Id, unknownButWellFormed, 10m), default);

        Assert.Equal(RejectionCode.RecipientNotFound, StoredTransfer(result).RejectionCode);
    }

    [Fact]
    public async Task Malformed_input_is_rejected_with_400_and_not_stored()
    {
        var sender = _store.AddCustomer();
        var source = _store.AddAccount(sender.Id, balance: 100m);

        var result = await _service.CreateAsync(
            sender.Id, Command(source.Id, "1234567890", 10.005m, reference: new string('x', 141)), default);

        var invalid = Assert.IsType<CreateTransferResult.Invalid>(result);
        Assert.Contains("amount", invalid.Errors.Keys);
        Assert.Contains("reference", invalid.Errors.Keys);
        Assert.Contains("destinationAccountNumber", invalid.Errors.Keys); // bad check digit
        Assert.Empty(_store.Transfers);
        Assert.Contains(_audit.Events, e => e.Outcome == "Invalid");
    }

    [Fact]
    public async Task Foreign_source_account_returns_not_found_and_is_audited() // RULE-03, E17
    {
        var attacker = _store.AddCustomer();
        var victimAccount = _store.AddAccount(_store.AddCustomer("Victim").Id, balance: 5_000m);
        var attackerAccount = _store.AddAccount(attacker.Id);

        var result = await _service.CreateAsync(
            attacker.Id, Command(victimAccount.Id, attackerAccount.AccountNumber, 100m), default);

        Assert.IsType<CreateTransferResult.SourceNotFound>(result);
        Assert.Equal(5_000m, victimAccount.Balance);
        Assert.Empty(_store.Transfers);
        Assert.Contains(_audit.Events, e => e.EventType == AuditEventTypes.AccessDenied);
    }

    [Fact]
    public async Task Same_key_and_body_replays_without_moving_money_twice() // E1
    {
        var sender = _store.AddCustomer();
        var source = _store.AddAccount(sender.Id, balance: 1_000m);
        var destination = _store.AddAccount(sender.Id);
        var command = Command(source.Id, destination.AccountNumber, 300m);

        var first = Assert.IsType<CreateTransferResult.Created>(await _service.CreateAsync(sender.Id, command, default));
        var second = Assert.IsType<CreateTransferResult.Created>(await _service.CreateAsync(sender.Id, command, default));

        Assert.Equal(first.TransferId, second.TransferId);
        Assert.False(first.Replayed);
        Assert.True(second.Replayed);
        Assert.Equal(700m, source.Balance);
        Assert.Single(_store.Transfers);
    }

    [Fact]
    public async Task Same_key_with_different_body_is_refused() // E2
    {
        var sender = _store.AddCustomer();
        var source = _store.AddAccount(sender.Id, balance: 1_000m);
        var destination = _store.AddAccount(sender.Id);
        var key = Guid.NewGuid();

        await _service.CreateAsync(sender.Id, Command(source.Id, destination.AccountNumber, 300m, key), default);
        var second = await _service.CreateAsync(sender.Id, Command(source.Id, destination.AccountNumber, 400m, key), default);

        Assert.IsType<CreateTransferResult.IdempotencyKeyReused>(second);
        Assert.Equal(700m, source.Balance);
    }

    [Fact]
    public async Task Losing_the_same_key_race_returns_the_winners_transfer()
    {
        var sender = _store.AddCustomer();
        var source = _store.AddAccount(sender.Id, balance: 1_000m);
        var destination = _store.AddAccount(sender.Id);
        var command = Command(source.Id, destination.AccountNumber, 300m);

        // A parallel request with the same key commits just before ours.
        var winner = Transfer.Create(
            sender.Id, command.IdempotencyKey, RequestHasher.Hash(command), source.Id, destination.Id,
            300m, "ILS", "Rent", TransferKind.Own, TestData.Now);
        _store.OnBeforeSave = () =>
        {
            _store.Transfers.Add(winner);
            _store.OnBeforeSave = null;
        };

        var result = Assert.IsType<CreateTransferResult.Created>(await _service.CreateAsync(sender.Id, command, default));

        Assert.Equal(winner.Id, result.TransferId);
        Assert.True(result.Replayed);
        Assert.Single(_store.Transfers);
    }

    [Fact]
    public async Task Daily_limit_counts_earlier_third_party_transfers_today() // US-06 #6
    {
        var sender = _store.AddCustomer();
        var source = _store.AddAccount(sender.Id, balance: 50_000m);
        var other = _store.AddAccount(_store.AddCustomer("Noa Cohen").Id);

        await _service.CreateAsync(sender.Id, Command(source.Id, other.AccountNumber, 10_000m), default);
        await _service.CreateAsync(sender.Id, Command(source.Id, other.AccountNumber, 5_000m), default);
        var third = await _service.CreateAsync(sender.Id, Command(source.Id, other.AccountNumber, 6_000m), default);

        Assert.Equal(RejectionCode.DailyLimitExceeded, StoredTransfer(third).RejectionCode);
        Assert.Equal(35_000m, source.Balance);
    }

    [Fact]
    public async Task Locks_the_customer_and_both_accounts()
    {
        var sender = _store.AddCustomer();
        var source = _store.AddAccount(sender.Id, balance: 100m);
        var destination = _store.AddAccount(sender.Id);

        await _service.CreateAsync(sender.Id, Command(source.Id, destination.AccountNumber, 10m), default);

        var (customerId, accountIds) = Assert.Single(_store.Locks);
        Assert.Equal(sender.Id, customerId);
        Assert.Equal(new[] { source.Id, destination.Id }.Order().ToArray(), accountIds);
    }
}
