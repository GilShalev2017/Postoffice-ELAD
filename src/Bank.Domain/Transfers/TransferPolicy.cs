using Bank.Domain.Accounts;

namespace Bank.Domain.Transfers;

/// <summary>
/// Business rules for a transfer, checked in a fixed order so the reported reason is
/// predictable (RULE-13): recipient, same account, status, currency, limits, funds.
/// Must be called while the accounts and the customer are locked (AD3).
/// </summary>
public static class TransferPolicy
{
    public static TransferKind DetermineKind(Account source, Account? destination) =>
        destination is not null && destination.CustomerId == source.CustomerId
            ? TransferKind.Own
            : TransferKind.ThirdParty;

    /// <param name="thirdPartyUsedToday">
    /// Sum of the customer's completed third-party transfers in the current business day.
    /// </param>
    /// <returns>The first rule that fails, or null when the transfer may proceed.</returns>
    public static RejectionCode? Evaluate(
        Account source,
        Account? destination,
        decimal amount,
        string currency,
        decimal thirdPartyUsedToday,
        TransferLimits limits)
    {
        if (destination is null)
        {
            return RejectionCode.RecipientNotFound;
        }

        if (destination.Id == source.Id)
        {
            return RejectionCode.SameAccount;
        }

        if (!source.IsActive || !destination.IsActive)
        {
            return RejectionCode.AccountNotActive;
        }

        if (source.Currency != currency || destination.Currency != currency)
        {
            return RejectionCode.CurrencyMismatch;
        }

        if (DetermineKind(source, destination) == TransferKind.ThirdParty)
        {
            if (amount > limits.PerTransfer)
            {
                return RejectionCode.PerTransferLimitExceeded;
            }

            if (thirdPartyUsedToday + amount > limits.Daily)
            {
                return RejectionCode.DailyLimitExceeded;
            }
        }

        if (!source.CanDebit(amount))
        {
            return RejectionCode.InsufficientFunds;
        }

        return null;
    }
}
