using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Bank.Api.Data;
using Bank.Api.Data.Configurations;
using Bank.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Bank.Api.Services;

/// <summary>
/// Money transfers (FR-30 to FR-37). CreateAsync follows the six steps of architecture section 5:
/// 1 validate format and ownership, 2 idempotency, 3 lock, 4 rules, 5 ledger, 6 audit and commit.
/// </summary>
public sealed class TransferService(BankDbContext db, AuditLog audit, TimeProvider time, BankOptions options)
{
    public const int MaxReferenceLength = 140;

    public async Task<CreateTransferResult> CreateAsync(Guid customerId, CreateTransferCommand command, CancellationToken ct)
    {
        // 1a. Format: malformed input is a 400 and is never stored.
        var errors = Validate(command);
        if (errors.Count > 0)
        {
            await audit.WriteAsync(AuditEventTypes.TransferAttempt, "Invalid", new { Fields = errors.Keys }, ct);
            return new CreateTransferResult.Invalid(errors);
        }

        // 1b. Ownership: a missing or foreign source account is a 404 (RULE-03).
        var sourceOwner = await db.Accounts.AsNoTracking()
            .Where(a => a.Id == command.SourceAccountId)
            .Select(a => (Guid?)a.CustomerId)
            .SingleOrDefaultAsync(ct);
        if (sourceOwner != customerId)
        {
            await audit.WriteAsync(AuditEventTypes.AccessDenied, "Denied", new { Resource = "Account", Id = command.SourceAccountId }, ct);
            return new CreateTransferResult.SourceNotFound();
        }

        // 2. Idempotency: the same key returns the stored result; a different body is refused (E1, E2).
        var hash = HashRequest(command);
        var existing = await FindByKeyAsync(customerId, command.IdempotencyKey, ct);
        if (existing is not null)
        {
            return Replay(existing, hash);
        }

        try
        {
            var transferId = await db.InTransactionAsync(() => ExecuteAsync(customerId, command, hash, ct), ct);
            return new CreateTransferResult.Created(transferId, Replayed: false);
        }
        catch (DbUpdateException ex) when (BankDbContext.IsUniqueViolation(ex, TransferConfiguration.IdempotencyIndex))
        {
            // Same-key race: a parallel request with this key committed first. Return its result.
            existing = await FindByKeyAsync(customerId, command.IdempotencyKey, ct)
                ?? throw new InvalidOperationException("Transfer missing after a duplicate key.", ex);
            return Replay(existing, hash);
        }
    }

    public async Task<LimitsView> GetLimitsAsync(Guid customerId, CancellationToken ct)
    {
        var used = await SumThirdPartyTodayAsync(customerId, time.GetUtcNow(), ct);
        return new LimitsView(
            options.PerTransferLimit, options.DailyLimit, used,
            Math.Max(0m, options.DailyLimit - used), options.DefaultCurrency);
    }

    /// <summary>
    /// Confirmation of payee (D7): masked name and currency. Missing and ineligible accounts give
    /// the same answer; every lookup is audited (E10, E11). Rate limiting is on the controller.
    /// </summary>
    public async Task<RecipientLookupResult> LookupRecipientAsync(string? accountNumber, CancellationToken ct)
    {
        var number = accountNumber?.Trim();
        if (!AccountNumber.IsValid(number))
        {
            return new RecipientLookupResult.Invalid();
        }

        var match = await (
                from a in db.Accounts.AsNoTracking()
                join c in db.Customers.AsNoTracking() on a.CustomerId equals c.Id
                where a.AccountNumber == number && a.Status == AccountStatus.Active && a.Type != AccountType.System
                select new { c.DisplayName, a.Currency })
            .SingleOrDefaultAsync(ct);

        await audit.WriteAsync(
            AuditEventTypes.RecipientLookup, match is null ? "NotFound" : "Found",
            new { MaskedNumber = AccountNumber.Mask(number!) }, ct);

        return match is null
            ? new RecipientLookupResult.NotFound()
            : new RecipientLookupResult.Found(new RecipientView(NameMasking.Mask(match.DisplayName), match.Currency));
    }

    private async Task<Guid> ExecuteAsync(Guid customerId, CreateTransferCommand command, byte[] hash, CancellationToken ct)
    {
        var now = time.GetUtcNow();

        // 3. Lock the customer, then both accounts; use only the rows loaded under the locks.
        var destinationId = await db.Accounts.AsNoTracking()
            .Where(a => a.AccountNumber == command.DestinationAccountNumber.Trim())
            .Select(a => (Guid?)a.Id)
            .SingleOrDefaultAsync(ct);
        var ids = destinationId is { } id
            ? new[] { command.SourceAccountId, id }
            : new[] { command.SourceAccountId };
        var locked = await db.LockForTransferAsync(customerId, ids, ct);

        var source = locked.Single(a => a.Id == command.SourceAccountId);
        var destination = destinationId is { } destId ? locked.Single(a => a.Id == destId) : null;
        if (destination is { IsSystem: true })
        {
            destination = null; // bank-internal accounts are never valid recipients
        }

        // 4. Business rules in fixed order, on locked data (RULE-13).
        var usedToday = await SumThirdPartyTodayAsync(customerId, now, ct);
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
            // 5. Post to the ledger: two entries that sum to zero.
            var (debit, credit) = TransferExecutor.Execute(transfer, source, destination!, now);
            db.LedgerEntries.AddRange(debit, credit);
        }

        db.Transfers.Add(transfer);

        // 6. Audit and save; the transaction commits when this method returns.
        await audit.WriteAsync(
            AuditEventTypes.TransferAttempt, transfer.Status.ToString(),
            new { TransferId = transfer.Id, transfer.Kind, RejectionCode = rejection?.ToApiCode() }, ct);
        await db.SaveChangesAsync(ct);
        return transfer.Id;
    }

    private Task<Transfer?> FindByKeyAsync(Guid customerId, Guid key, CancellationToken ct) =>
        db.Transfers.AsNoTracking().SingleOrDefaultAsync(t => t.CustomerId == customerId && t.IdempotencyKey == key, ct);

    /// <summary>Completed third-party transfers sent today, where today is the Asia/Jerusalem calendar day (D8).</summary>
    private async Task<decimal> SumThirdPartyTodayAsync(Guid customerId, DateTimeOffset now, CancellationToken ct)
    {
        var (dayStart, dayEnd) = BusinessDay.RangeContaining(now, options.BusinessTimeZone);
        return await db.Transfers
            .Where(t => t.CustomerId == customerId
                        && t.Kind == TransferKind.ThirdParty
                        && t.Status == TransferStatus.Completed
                        && t.CreatedAt >= dayStart && t.CreatedAt < dayEnd)
            .SumAsync(t => (decimal?)t.Amount, ct) ?? 0m;
    }

    private static CreateTransferResult Replay(Transfer existing, byte[] hash) =>
        existing.RequestHash.AsSpan().SequenceEqual(hash)
            ? new CreateTransferResult.Created(existing.Id, Replayed: true)
            : new CreateTransferResult.IdempotencyKeyReused();

    /// <summary>Hash of the meaningful fields, so "500" and "500.00" count as the same request.</summary>
    private static byte[] HashRequest(CreateTransferCommand c) =>
        SHA256.HashData(Encoding.UTF8.GetBytes(string.Join(
            '|',
            c.SourceAccountId.ToString("N"),
            c.DestinationAccountNumber.Trim(),
            c.Amount.ToString("0.00", CultureInfo.InvariantCulture),
            c.Currency,
            c.Reference?.Trim() ?? string.Empty)));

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

        if (!AccountNumber.IsValid(c.DestinationAccountNumber.Trim()))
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
