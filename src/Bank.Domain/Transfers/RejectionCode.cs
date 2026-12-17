namespace Bank.Domain.Transfers;

/// <summary>
/// Business-rule failures that are stored on a Rejected transfer (D6, AD4).
/// Malformed input (bad amount format, reference too long) is not a rejection:
/// the API answers 400 and nothing is stored.
/// </summary>
public enum RejectionCode
{
    RecipientNotFound = 1,
    SameAccount = 2,
    AccountNotActive = 3,
    CurrencyMismatch = 4,
    PerTransferLimitExceeded = 5,
    DailyLimitExceeded = 6,
    InsufficientFunds = 7,
}

public static class RejectionCodeExtensions
{
    /// <summary>The wire format used in the API, e.g. "INSUFFICIENT_FUNDS".</summary>
    public static string ToApiCode(this RejectionCode code) => code switch
    {
        RejectionCode.RecipientNotFound => "RECIPIENT_NOT_FOUND",
        RejectionCode.SameAccount => "SAME_ACCOUNT",
        RejectionCode.AccountNotActive => "ACCOUNT_NOT_ACTIVE",
        RejectionCode.CurrencyMismatch => "CURRENCY_MISMATCH",
        RejectionCode.PerTransferLimitExceeded => "PER_TRANSFER_LIMIT_EXCEEDED",
        RejectionCode.DailyLimitExceeded => "DAILY_LIMIT_EXCEEDED",
        RejectionCode.InsufficientFunds => "INSUFFICIENT_FUNDS",
        _ => throw new ArgumentOutOfRangeException(nameof(code), code, null),
    };
}
