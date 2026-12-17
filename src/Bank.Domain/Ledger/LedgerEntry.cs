namespace Bank.Domain.Ledger;

/// <summary>One immutable debit or credit on one account. Rows are insert-only (D9).</summary>
public sealed class LedgerEntry
{
    private LedgerEntry()
    {
        // Used by EF Core.
    }

    /// <summary>Database identity; increasing, used as the history cursor.</summary>
    public long Id { get; private set; }

    public Guid AccountId { get; private set; }
    public Guid TransferId { get; private set; }

    /// <summary>Signed: negative for a debit, positive for a credit.</summary>
    public decimal Amount { get; private set; }

    public decimal BalanceAfter { get; private set; }
    public string Description { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; private set; }

    public static LedgerEntry Create(
        Guid accountId,
        Guid transferId,
        decimal amount,
        decimal balanceAfter,
        string description,
        DateTimeOffset now)
    {
        if (amount == 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), "A ledger entry cannot be zero.");
        }

        return new LedgerEntry
        {
            AccountId = accountId,
            TransferId = transferId,
            Amount = amount,
            BalanceAfter = balanceAfter,
            Description = description,
            CreatedAt = now,
        };
    }
}
