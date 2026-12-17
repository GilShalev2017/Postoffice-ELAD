using Bank.Application.Abstractions;
using Bank.Domain.Transfers;

namespace Bank.Application.Transfers;

/// <summary>Remaining third-party limit for today, shown on the transfer screen (FR-37).</summary>
public sealed class TransferLimitsService(IBankStore store, IClock clock, BankOptions options)
{
    public async Task<LimitsView> GetAsync(Guid customerId, CancellationToken ct)
    {
        var (start, end) = BusinessDay.RangeContaining(clock.UtcNow, options.BusinessTimeZone);
        var used = await store.SumCompletedThirdPartyAsync(customerId, start, end, ct);

        return new LimitsView(
            options.PerTransferLimit,
            options.DailyLimit,
            used,
            Math.Max(0m, options.DailyLimit - used),
            options.DefaultCurrency);
    }
}

public sealed record LimitsView(
    decimal PerTransfer, decimal DailyLimit, decimal UsedToday, decimal RemainingToday, string Currency);
