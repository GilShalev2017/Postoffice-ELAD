namespace Bank.Domain.Common;

/// <summary>Rules for monetary amounts and currency codes (D4, RULE-01).</summary>
public static class MoneyRules
{
    /// <summary>Maximum decimal places accepted for an amount. No silent rounding.</summary>
    public const int MaxDecimalPlaces = 2;

    /// <summary>True when the amount is positive and has at most 2 decimal places.</summary>
    public static bool IsValidTransferAmount(decimal amount) =>
        amount > 0m && decimal.Round(amount, MaxDecimalPlaces) == amount;

    /// <summary>True for a 3-letter upper-case ISO 4217 style code, e.g. "ILS".</summary>
    public static bool IsValidCurrency(string? currency) =>
        currency is { Length: 3 } && currency.All(c => c is >= 'A' and <= 'Z');
}
