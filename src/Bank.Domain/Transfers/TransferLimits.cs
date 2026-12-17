namespace Bank.Domain.Transfers;

/// <summary>Limits for third-party transfers (D8, A3). Values come from configuration.</summary>
public sealed record TransferLimits(decimal PerTransfer, decimal Daily)
{
    public static TransferLimits Default { get; } = new(PerTransfer: 10_000m, Daily: 20_000m);
}
