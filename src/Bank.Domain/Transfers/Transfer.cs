namespace Bank.Domain.Transfers;

/// <summary>
/// A request to move money. It is created Pending in memory and saved only once it is
/// Completed or Rejected, inside the same database transaction (D6).
/// </summary>
public sealed class Transfer
{
    private Transfer()
    {
        // Used by EF Core.
    }

    public Guid Id { get; private set; }

    /// <summary>The customer who initiated the transfer (the system customer for opening deposits).</summary>
    public Guid CustomerId { get; private set; }

    public Guid IdempotencyKey { get; private set; }

    /// <summary>SHA-256 of the normalised request body; detects key reuse with a different body (E2).</summary>
    public byte[] RequestHash { get; private set; } = [];

    public Guid SourceAccountId { get; private set; }

    /// <summary>Null only when the recipient account could not be found.</summary>
    public Guid? DestinationAccountId { get; private set; }

    public decimal Amount { get; private set; }
    public string Currency { get; private set; } = string.Empty;
    public string? Reference { get; private set; }
    public TransferKind Kind { get; private set; }
    public TransferStatus Status { get; private set; }
    public RejectionCode? RejectionCode { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }

    public static Transfer Create(
        Guid customerId,
        Guid idempotencyKey,
        byte[] requestHash,
        Guid sourceAccountId,
        Guid? destinationAccountId,
        decimal amount,
        string currency,
        string? reference,
        TransferKind kind,
        DateTimeOffset now) => new()
        {
            Id = Guid.NewGuid(),
            CustomerId = customerId,
            IdempotencyKey = idempotencyKey,
            RequestHash = requestHash,
            SourceAccountId = sourceAccountId,
            DestinationAccountId = destinationAccountId,
            Amount = amount,
            Currency = currency,
            Reference = string.IsNullOrWhiteSpace(reference) ? null : reference.Trim(),
            Kind = kind,
            Status = TransferStatus.Pending,
            CreatedAt = now,
        };

    public void Reject(RejectionCode code)
    {
        EnsurePending();
        Status = TransferStatus.Rejected;
        RejectionCode = code;
    }

    internal void MarkCompleted(DateTimeOffset now)
    {
        EnsurePending();
        Status = TransferStatus.Completed;
        CompletedAt = now;
    }

    private void EnsurePending()
    {
        if (Status != TransferStatus.Pending)
        {
            throw new InvalidOperationException($"Transfer {Id} is already {Status}.");
        }
    }
}
