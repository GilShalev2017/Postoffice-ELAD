using Bank.Application.Abstractions;
using Bank.Application.Queries;
using Bank.Domain.Accounts;

namespace Bank.Application.Transfers;

/// <summary>
/// Confirmation of payee (D7): masked name and currency for an account number.
/// Missing and ineligible accounts give the same answer; every lookup is audited (E10, E11).
/// Rate limiting is applied by the API.
/// </summary>
public sealed class RecipientLookupService(IBankQueries queries, IAuditLog audit)
{
    public async Task<RecipientLookupResult> LookupAsync(string? accountNumber, CancellationToken ct)
    {
        var number = accountNumber?.Trim();
        if (!AccountNumber.IsValid(number))
        {
            return new RecipientLookupResult.Invalid();
        }

        var recipient = await queries.FindRecipientAsync(number!, ct);
        await audit.WriteAsync(
            new AuditEvent(
                AuditEventTypes.RecipientLookup,
                recipient is null ? "NotFound" : "Found",
                new { MaskedNumber = AccountNumber.Mask(number!) }),
            ct);

        return recipient is null
            ? new RecipientLookupResult.NotFound()
            : new RecipientLookupResult.Found(recipient);
    }
}

public abstract record RecipientLookupResult
{
    private RecipientLookupResult()
    {
    }

    public sealed record Found(RecipientView Recipient) : RecipientLookupResult;

    public sealed record NotFound : RecipientLookupResult;

    public sealed record Invalid : RecipientLookupResult;
}
