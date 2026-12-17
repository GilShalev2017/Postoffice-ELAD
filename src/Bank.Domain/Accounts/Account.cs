using Bank.Domain.Common;

namespace Bank.Domain.Accounts;

/// <summary>
/// A money container owned by one customer. The balance only changes through
/// <see cref="Transfers.TransferExecutor"/>, which always writes matching ledger entries.
/// </summary>
public sealed class Account
{
    private Account()
    {
        // Used by EF Core.
    }

    public Guid Id { get; private set; }
    public Guid CustomerId { get; private set; }
    public string AccountNumber { get; private set; } = string.Empty;
    public AccountType Type { get; private set; }
    public string Currency { get; private set; } = string.Empty;
    public AccountStatus Status { get; private set; }
    public decimal Balance { get; private set; }
    public decimal OverdraftLimit { get; private set; }
    public byte[] RowVersion { get; private set; } = [];
    public DateTimeOffset CreatedAt { get; private set; }

    public bool IsActive => Status == AccountStatus.Active;
    public bool IsSystem => Type == AccountType.System;

    public static Account Open(
        Guid customerId,
        AccountType type,
        string currency,
        string accountNumber,
        DateTimeOffset now)
    {
        if (!MoneyRules.IsValidCurrency(currency))
        {
            throw new ArgumentException($"Invalid currency '{currency}'.", nameof(currency));
        }

        if (!global::Bank.Domain.Accounts.AccountNumber.IsValid(accountNumber))
        {
            throw new ArgumentException("Invalid account number.", nameof(accountNumber));
        }

        return new Account
        {
            Id = Guid.NewGuid(),
            CustomerId = customerId,
            AccountNumber = accountNumber,
            Type = type,
            Currency = currency,
            Status = AccountStatus.Active,
            Balance = 0m,
            OverdraftLimit = 0m, // D5: no overdraft in the MVP
            CreatedAt = now,
        };
    }

    /// <summary>
    /// RULE-06: balance plus overdraft limit must cover the amount.
    /// System accounts are exempt because they represent the bank's own books.
    /// </summary>
    public bool CanDebit(decimal amount) => IsSystem || Balance - amount >= -OverdraftLimit;

    public void ChangeStatus(AccountStatus status) => Status = status;

    internal decimal Debit(decimal amount)
    {
        EnsurePositive(amount);
        if (!CanDebit(amount))
        {
            // Defence in depth: TransferPolicy rejects this case before we get here.
            throw new InvalidOperationException("Debit would exceed the overdraft limit.");
        }

        Balance -= amount;
        return Balance;
    }

    internal decimal Credit(decimal amount)
    {
        EnsurePositive(amount);
        Balance += amount;
        return Balance;
    }

    private static void EnsurePositive(decimal amount)
    {
        if (amount <= 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), "Amount must be positive.");
        }
    }
}
