namespace Bank.Application.Transfers;

/// <summary>Outcome of a create-transfer request, mapped to HTTP by the API (AD4).</summary>
public abstract record CreateTransferResult
{
    private CreateTransferResult()
    {
    }

    /// <summary>201: the transfer is stored as Completed or Rejected. Replayed = same key seen before.</summary>
    public sealed record Created(Guid TransferId, bool Replayed) : CreateTransferResult;

    /// <summary>400: malformed input; nothing stored.</summary>
    public sealed record Invalid(IReadOnlyDictionary<string, string[]> Errors) : CreateTransferResult;

    /// <summary>404: the source account does not exist or is not the caller's.</summary>
    public sealed record SourceNotFound : CreateTransferResult;

    /// <summary>422: the idempotency key was already used with a different request body.</summary>
    public sealed record IdempotencyKeyReused : CreateTransferResult;
}
