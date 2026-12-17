using Bank.Application.Abstractions;
using Bank.Domain.Accounts;
using Bank.Domain.Common;
using Bank.Domain.Transfers;

namespace Bank.Application.Transfers;

/// <summary>
/// Creates a transfer (FR-30 to FR-36). Flow, see architecture section 5:
/// 1 validate format and ownership, 2 idempotency, 3 lock, 4 rules, 5 ledger, 6 audit and commit.
/// </summary>
public sealed class TransferService(IBankStore store, IAuditLog audit, IClock clock, BankOptions options)
{
    public const int MaxReferenceLength = 140;

    public async Task<CreateTransferResult> CreateAsync(Guid customerId, CreateTransferCommand command, CancellationToken ct)
    {
        // 1. Format: malformed input is answered with 400 and never stored.
        var errors = Validate(command);
        if (errors.Count > 0)
        {
            await audit.WriteAsync(new AuditEvent(AuditEventTypes.TransferAttempt, "Invalid", new { Fields = errors.Keys }), ct);
            return new CreateTransferResult.Invalid(errors);
        }

        // 1. Ownership: a foreign or missing source account is a 404, not a stored rejection (RULE-03).
        var source = await store.FindAccountRefAsync(command.SourceAccountId, ct);
        if (source is null || source.CustomerId != customerId)
        {
            await audit.WriteAsync(new AuditEvent(AuditEventTypes.AccessDenied, "Denied", new { Resource = "Account", Id = command.SourceAccountId }), ct);
            return new CreateTransferResult.SourceNotFound();
        }

        // 2. Idempotency: same key returns the stored result; a different body is refused (E1, E2).
        var hash = RequestHasher.Hash(command);
        var existing = await store.FindTransferByKeyAsync(customerId, command.IdempotencyKey, ct);
        if (existing is not null)
        {
            return Replay(existing, hash);
        }

        try
        {
            var transferId = await store.InTransactionAsync(c => ExecuteAsync(customerId, command, hash, c), ct);
            return new CreateTransferResult.Created(transferId, Replayed: false);
        }
        catch (DuplicateIdempotencyKeyException)
        {
            // Same-key race: a parallel request with this key committed first.
            existing = await store.FindTransferByKeyAsync(customerId, command.IdempotencyKey, ct)
                ?? throw new InvalidOperationException("Transfer vanished after a duplicate key.");
            return Replay(existing, hash);
        }
    }

    private async Task<Guid> ExecuteAsync(Guid customerId, CreateTransferCommand command, byte[] hash, CancellationToken ct)
    {
        var now = clock.UtcNow;

        // 3. Lock the customer, then both accounts, and work only with the freshly loaded rows.
        var destinationRef = await store.FindAccountRefByNumberAsync(command.DestinationAccountNumber.Trim(), ct);
        var ids = destinationRef is null
            ? new[] { command.SourceAccountId }
            : new[] { command.SourceAccountId, destinationRef.Id };
        var locked = await store.LockForTransferAsync(customerId, ids, ct);

        var source = locked.Single(a => a.Id == command.SourceAccountId);
        var destination = destinationRef is null ? null : locked.Single(a => a.Id == destinationRef.Id);
        if (destination is { IsSystem: true })
        {
            destination = null; // bank-internal accounts are never valid recipients
        }

        // 4. Rules, in fixed order, against locked data (RULE-13).
        var (dayStart, dayEnd) = BusinessDay.RangeContaining(now, options.BusinessTimeZone);
        var usedToday = await store.SumCompletedThirdPartyAsync(customerId, dayStart, dayEnd, ct);

        var transfer = Transfer.Create(
            customerId, command.IdempotencyKey, hash, source.Id, destination?.Id, command.Amount,
            command.Currency, command.Reference, TransferPolicy.DetermineKind(source, destination), now);

        var rejection = TransferPolicy.Evaluate(source, destination, command.Amount, command.Currency, usedToday, options.Limits);
        if (rejection is { } code)
        {
            transfer.Reject(code);
        }
        else
        {
            // 5. Post to the ledger.
            var (debit, credit) = TransferExecutor.Execute(transfer, source, destination!, now);
            store.Add(debit);
            store.Add(credit);
        }

        store.Add(transfer);

        // 6. Audit and commit (the transaction commits when this method returns).
        await audit.WriteAsync(
            new AuditEvent(
                AuditEventTypes.TransferAttempt,
                transfer.Status.ToString(),
                new { TransferId = transfer.Id, transfer.Kind, RejectionCode = rejection?.ToApiCode() }),
            ct);
        await store.SaveChangesAsync(ct);
        return transfer.Id;
    }

    private static CreateTransferResult Replay(Transfer existing, byte[] hash) =>
        existing.RequestHash.AsSpan().SequenceEqual(hash)
            ? new CreateTransferResult.Created(existing.Id, Replayed: true)
            : new CreateTransferResult.IdempotencyKeyReused();

    private static Dictionary<string, string[]> Validate(CreateTransferCommand c)
    {
        var errors = new Dictionary<string, string[]>();

        if (c.IdempotencyKey == Guid.Empty)
        {
            errors["idempotencyKey"] = ["An Idempotency-Key header with a UUID is required."];
        }

        if (!MoneyRules.IsValidTransferAmount(c.Amount))
        {
            errors["amount"] = ["Amount must be greater than 0 with at most 2 decimal places."];
        }

        if (!MoneyRules.IsValidCurrency(c.Currency))
        {
            errors["currency"] = ["Currency must be a 3-letter code such as ILS."];
        }

        if (!AccountNumber.IsValid(c.DestinationAccountNumber?.Trim()))
        {
            errors["destinationAccountNumber"] = ["Account number is not valid. Check the digits."];
        }

        if (c.Reference is { Length: > MaxReferenceLength })
        {
            errors["reference"] = [$"Reference can be at most {MaxReferenceLength} characters."];
        }

        return errors;
    }
}
