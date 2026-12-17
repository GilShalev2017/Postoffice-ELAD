using Bank.Domain.Transfers;

namespace Bank.Application;

/// <summary>Business settings, bound from configuration section "Bank" (A2-A4, D8).</summary>
public sealed class BankOptions
{
    public const string SectionName = "Bank";

    public string DefaultCurrency { get; set; } = "ILS";
    public decimal OpeningDepositChecking { get; set; } = 10_000m;
    public decimal OpeningDepositSavings { get; set; } = 5_000m;
    public decimal PerTransferLimit { get; set; } = 10_000m;
    public decimal DailyLimit { get; set; } = 20_000m;
    public string BusinessTimeZoneId { get; set; } = "Asia/Jerusalem";

    public TransferLimits Limits => new(PerTransferLimit, DailyLimit);
    public TimeZoneInfo BusinessTimeZone => TimeZoneInfo.FindSystemTimeZoneById(BusinessTimeZoneId);
}
