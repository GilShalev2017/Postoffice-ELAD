using Bank.Domain.Accounts;
using Bank.Domain.Transfers;

namespace Bank.UnitTests;

/// <summary>Builders for domain objects used across tests.</summary>
internal static class TestData
{
    public static readonly DateTimeOffset Now = new(2026, 12, 17, 10, 0, 0, TimeSpan.Zero);

    public static Account NewAccount(Guid? customerId = null, decimal balance = 0m, string currency = "ILS")
    {
        var account = Account.Open(
            customerId ?? Guid.NewGuid(), AccountType.Checking, currency, AccountNumber.Generate(), Now);
        if (balance > 0m)
        {
            Fund(account, balance);
        }

        return account;
    }

    /// <summary>Funds an account the same way production does: an opening deposit from equity.</summary>
    public static void Fund(Account account, decimal amount)
    {
        var equity = Account.Open(Guid.NewGuid(), AccountType.System, account.Currency, AccountNumber.Generate(), Now);
        var deposit = Transfer.Create(
            Guid.NewGuid(), Guid.NewGuid(), [], equity.Id, account.Id, amount, account.Currency,
            reference: null, TransferKind.OpeningDeposit, Now);
        TransferExecutor.Execute(deposit, equity, account, Now);
    }

    public static Transfer NewTransfer(Account source, Account destination, decimal amount) =>
        Transfer.Create(
            source.CustomerId, Guid.NewGuid(), [], source.Id, destination.Id, amount, source.Currency,
            reference: "test", TransferPolicy.DetermineKind(source, destination), Now);
}
