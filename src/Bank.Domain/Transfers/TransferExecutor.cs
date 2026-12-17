using Bank.Domain.Accounts;
using Bank.Domain.Ledger;

namespace Bank.Domain.Transfers;

/// <summary>
/// Moves money for a transfer that passed <see cref="TransferPolicy"/>: debits the source,
/// credits the destination and returns two ledger entries that sum to zero (RULE-12).
/// </summary>
public static class TransferExecutor
{
    public static (LedgerEntry Debit, LedgerEntry Credit) Execute(
        Transfer transfer,
        Account source,
        Account destination,
        DateTimeOffset now)
    {
        // Check state before touching balances, so a second execution can never move money twice.
        if (transfer.Status != TransferStatus.Pending)
        {
            throw new InvalidOperationException($"Transfer {transfer.Id} is already {transfer.Status}.");
        }

        if (transfer.SourceAccountId != source.Id || transfer.DestinationAccountId != destination.Id)
        {
            throw new InvalidOperationException("Accounts do not match the transfer.");
        }

        var sourceBalance = source.Debit(transfer.Amount);
        var destinationBalance = destination.Credit(transfer.Amount);
        transfer.MarkCompleted(now);

        var isOpening = transfer.Kind == TransferKind.OpeningDeposit;
        var debitText = isOpening
            ? $"Opening deposit to {AccountNumber.Mask(destination.AccountNumber)}"
            : $"Transfer to {AccountNumber.Mask(destination.AccountNumber)}";
        var creditText = isOpening
            ? "Opening deposit"
            : $"Transfer from {AccountNumber.Mask(source.AccountNumber)}";

        var debit = LedgerEntry.Create(source.Id, transfer.Id, -transfer.Amount, sourceBalance, debitText, now);
        var credit = LedgerEntry.Create(destination.Id, transfer.Id, transfer.Amount, destinationBalance, creditText, now);
        return (debit, credit);
    }
}
