namespace Bank.Infrastructure.Persistence;

/// <summary>
/// The bank's own customer and its ILS equity account, seeded by the initial migration.
/// Equity funds opening deposits, so the books always sum to zero (architecture section 4).
/// </summary>
public static class SystemData
{
    public static readonly Guid SystemCustomerId = new("00000000-0000-0000-0000-000000000001");
    public static readonly Guid EquityIlsAccountId = new("00000000-0000-0000-0000-000000000101");
    public const string SystemExternalId = "system:bank";
    public const string EquityIlsAccountNumber = "9000000001"; // valid Luhn check digit
    public static readonly DateTimeOffset SeededAt = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
}
