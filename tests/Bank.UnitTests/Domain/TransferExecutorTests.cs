using Bank.Domain.Transfers;
using static Bank.UnitTests.TestData;

namespace Bank.UnitTests.Domain;

public class TransferExecutorTests
{
    [Fact]
    public void Moves_money_and_writes_two_entries_that_sum_to_zero() // US-05 #1, RULE-12
    {
        var source = NewAccount(balance: 1_000m);
        var destination = NewAccount();
        var transfer = NewTransfer(source, destination, 300m);

        var (debit, credit) = TransferExecutor.Execute(transfer, source, destination, Now);

        Assert.Equal(700m, source.Balance);
        Assert.Equal(300m, destination.Balance);
        Assert.Equal(-300m, debit.Amount);
        Assert.Equal(300m, credit.Amount);
        Assert.Equal(0m, debit.Amount + credit.Amount);
        Assert.Equal(700m, debit.BalanceAfter);
        Assert.Equal(300m, credit.BalanceAfter);
        Assert.Equal(TransferStatus.Completed, transfer.Status);
        Assert.Equal(Now, transfer.CompletedAt);
    }

    [Fact]
    public void Executing_a_completed_transfer_again_throws_without_moving_money()
    {
        var source = NewAccount(balance: 1_000m);
        var destination = NewAccount();
        var transfer = NewTransfer(source, destination, 300m);
        TransferExecutor.Execute(transfer, source, destination, Now);

        Assert.Throws<InvalidOperationException>(() => TransferExecutor.Execute(transfer, source, destination, Now));

        Assert.Equal(700m, source.Balance);
        Assert.Equal(300m, destination.Balance);
    }

    [Fact]
    public void Debit_beyond_balance_throws_and_leaves_balances_unchanged()
    {
        var source = NewAccount(balance: 100m);
        var destination = NewAccount();
        var transfer = NewTransfer(source, destination, 150m);

        Assert.Throws<InvalidOperationException>(() => TransferExecutor.Execute(transfer, source, destination, Now));

        Assert.Equal(100m, source.Balance);
        Assert.Equal(0m, destination.Balance);
        Assert.Equal(TransferStatus.Pending, transfer.Status);
    }

    [Fact]
    public void Accounts_that_do_not_match_the_transfer_are_refused()
    {
        var source = NewAccount(balance: 100m);
        var transfer = NewTransfer(source, NewAccount(), 10m);

        Assert.Throws<InvalidOperationException>(() => TransferExecutor.Execute(transfer, source, NewAccount(), Now));
    }

    [Fact]
    public void A_completed_transfer_cannot_be_rejected()
    {
        var source = NewAccount(balance: 100m);
        var destination = NewAccount();
        var transfer = NewTransfer(source, destination, 10m);
        TransferExecutor.Execute(transfer, source, destination, Now);

        Assert.Throws<InvalidOperationException>(() => transfer.Reject(RejectionCode.InsufficientFunds));
    }

    [Fact]
    public void Every_rejection_code_has_an_api_code()
    {
        foreach (var code in Enum.GetValues<RejectionCode>())
        {
            Assert.Matches("^[A-Z_]+$", code.ToApiCode());
        }
    }
}
