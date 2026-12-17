using Bank.Domain.Transfers;

namespace Bank.Application.Queries;

/// <summary>
/// Read side: projections straight from the database. Every method takes the caller's
/// customer id and returns null / empty for resources the caller does not own (FR-51).
/// </summary>
public interface IBankQueries
{
    Task<IReadOnlyList<AccountView>> GetAccountsAsync(Guid customerId, CancellationToken ct);

    Task<AccountView?> GetAccountAsync(Guid customerId, Guid accountId, CancellationToken ct);

    /// <summary>Null when the account is not the caller's.</summary>
    Task<Page<TransactionView>?> GetTransactionsAsync(
        Guid customerId, Guid accountId, HistoryFilter filter, string? cursor, int limit, CancellationToken ct);

    Task<Page<TransferView>> GetTransfersAsync(
        Guid customerId, TransferListFilter filter, string? cursor, int limit, CancellationToken ct);

    /// <summary>The sender sees any of their transfers; a recipient sees only completed incoming ones (FR-42).</summary>
    Task<TransferView?> GetTransferAsync(Guid customerId, Guid transferId, CancellationToken ct);

    /// <summary>Active, non-system account with that number, or null.</summary>
    Task<RecipientView?> FindRecipientAsync(string accountNumber, CancellationToken ct);
}

public sealed record Page<T>(IReadOnlyList<T> Items, string? NextCursor);

public sealed record AccountView(
    Guid Id,
    string AccountNumber,
    string MaskedNumber,
    string Type,
    string Currency,
    string Status,
    decimal Balance);

public enum Direction
{
    In = 1,
    Out = 2,
}

public sealed record HistoryFilter(DateTimeOffset? FromUtc, DateTimeOffset? ToUtc, Direction? Direction);

public sealed record TransactionView(
    long Id,
    DateTimeOffset Date,
    string Description,
    decimal Amount,
    decimal BalanceAfter,
    string? Reference,
    Guid TransferId);

public sealed record TransferListFilter(TransferStatus? Status, DateTimeOffset? FromUtc, DateTimeOffset? ToUtc);

public sealed record TransferView(
    Guid Id,
    string Direction,
    string Kind,
    string Status,
    string? RejectionCode,
    decimal Amount,
    string Currency,
    string? Reference,
    Guid? SourceAccountId,
    string SourceMaskedNumber,
    string? DestinationMaskedNumber,
    string? DestinationMaskedName,
    DateTimeOffset CreatedAt,
    DateTimeOffset? CompletedAt);

public sealed record RecipientView(string MaskedName, string Currency);
