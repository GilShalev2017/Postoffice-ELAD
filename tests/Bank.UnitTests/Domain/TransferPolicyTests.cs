using Bank.Domain.Accounts;
using Bank.Domain.Transfers;
using static Bank.UnitTests.TestData;

namespace Bank.UnitTests.Domain;

public class TransferPolicyTests
{
    private static readonly TransferLimits Limits = TransferLimits.Default; // 10,000 / 20,000

    private static RejectionCode? Evaluate(Account source, Account? destination, decimal amount, decimal usedToday = 0m) =>
        TransferPolicy.Evaluate(source, destination, amount, "ILS", usedToday, Limits);

    [Fact]
    public void Own_transfer_within_balance_is_allowed()
    {
        var customer = Guid.NewGuid();
        var source = NewAccount(customer, balance: 1_000m);
        var destination = NewAccount(customer);

        Assert.Null(Evaluate(source, destination, 300m));
        Assert.Equal(TransferKind.Own, TransferPolicy.DetermineKind(source, destination));
    }

    [Fact]
    public void Transfer_of_exactly_the_full_balance_is_allowed() // E6
    {
        var source = NewAccount(balance: 1_000m);
        Assert.Null(Evaluate(source, NewAccount(), 1_000m));
    }

    [Fact]
    public void Missing_recipient_is_rejected() =>
        Assert.Equal(RejectionCode.RecipientNotFound, Evaluate(NewAccount(balance: 100m), null, 10m));

    [Fact]
    public void Same_account_is_rejected()
    {
        var account = NewAccount(balance: 100m);
        Assert.Equal(RejectionCode.SameAccount, Evaluate(account, account, 10m));
    }

    [Theory]
    [InlineData(AccountStatus.Frozen)]
    [InlineData(AccountStatus.Closed)]
    public void Inactive_destination_is_rejected(AccountStatus status)
    {
        var destination = NewAccount();
        destination.ChangeStatus(status);

        Assert.Equal(RejectionCode.AccountNotActive, Evaluate(NewAccount(balance: 100m), destination, 10m));
    }

    [Fact]
    public void Inactive_source_is_rejected()
    {
        var source = NewAccount(balance: 100m);
        source.ChangeStatus(AccountStatus.Frozen);

        Assert.Equal(RejectionCode.AccountNotActive, Evaluate(source, NewAccount(), 10m));
    }

    [Fact]
    public void Different_currency_is_rejected() =>
        Assert.Equal(
            RejectionCode.CurrencyMismatch,
            Evaluate(NewAccount(balance: 100m), NewAccount(currency: "USD"), 10m));

    [Fact]
    public void Third_party_transfer_above_per_transfer_limit_is_rejected() =>
        Assert.Equal(
            RejectionCode.PerTransferLimitExceeded,
            Evaluate(NewAccount(balance: 50_000m), NewAccount(), 10_000.01m));

    [Fact]
    public void Third_party_transfer_at_per_transfer_limit_is_allowed() =>
        Assert.Null(Evaluate(NewAccount(balance: 50_000m), NewAccount(), 10_000m));

    [Fact]
    public void Third_party_transfer_over_daily_limit_is_rejected() => // US-06 #6
        Assert.Equal(
            RejectionCode.DailyLimitExceeded,
            Evaluate(NewAccount(balance: 50_000m), NewAccount(), 6_000m, usedToday: 15_000m));

    [Fact]
    public void Third_party_transfer_reaching_daily_limit_exactly_is_allowed() =>
        Assert.Null(Evaluate(NewAccount(balance: 50_000m), NewAccount(), 5_000m, usedToday: 15_000m));

    [Fact]
    public void Own_transfers_ignore_third_party_limits() // US-05 #5
    {
        var customer = Guid.NewGuid();
        var source = NewAccount(customer, balance: 30_000m);

        Assert.Null(Evaluate(source, NewAccount(customer), 25_000m, usedToday: 20_000m));
    }

    [Fact]
    public void Insufficient_funds_is_rejected() => // US-05 #3
        Assert.Equal(RejectionCode.InsufficientFunds, Evaluate(NewAccount(balance: 1_000m), NewAccount(), 1_500m));

    [Fact]
    public void Status_is_reported_before_funds() // RULE-13
    {
        var destination = NewAccount();
        destination.ChangeStatus(AccountStatus.Closed);

        Assert.Equal(RejectionCode.AccountNotActive, Evaluate(NewAccount(balance: 10m), destination, 500m));
    }

    [Fact]
    public void Limits_are_reported_before_funds() => // RULE-13
        Assert.Equal(
            RejectionCode.PerTransferLimitExceeded,
            Evaluate(NewAccount(balance: 10m), NewAccount(), 12_000m));
}
