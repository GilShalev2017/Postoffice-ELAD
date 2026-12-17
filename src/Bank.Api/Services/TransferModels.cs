namespace Bank.Api.Services;

public sealed record CreateTransferCommand(
    Guid IdempotencyKey,
    Guid SourceAccountId,
    string DestinationAccountNumber,
    decimal Amount,
    string Currency,
    string? Reference);

/// <summary>Outcome of a create-transfer request; the controller maps it to HTTP (AD4).</summary>
public abstract record CreateTransferResult
{
    private CreateTransferResult()
    {
    }

    /// <summary>201: stored as Completed or Rejected. Replayed = the same key was seen before.</summary>
    public sealed record Created(Guid TransferId, bool Replayed) : CreateTransferResult;

    /// <summary>400: malformed input; nothing stored.</summary>
    public sealed record Invalid(IReadOnlyDictionary<string, string[]> Errors) : CreateTransferResult;

    /// <summary>404: the source account does not exist or is not the caller's.</summary>
    public sealed record SourceNotFound : CreateTransferResult;

    /// <summary>422: the idempotency key was already used with a different body.</summary>
    public sealed record IdempotencyKeyReused : CreateTransferResult;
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

public sealed record LimitsView(
    decimal PerTransfer, decimal DailyLimit, decimal UsedToday, decimal RemainingToday, string Currency);
