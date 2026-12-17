using Bank.Api.Domain;

namespace Bank.Api.Services;

public sealed record Page<T>(IReadOnlyList<T> Items, string? NextCursor);

public sealed record AccountView(
    Guid Id, string AccountNumber, string MaskedNumber, string Type, string Currency, string Status, decimal Balance);

public enum Direction
{
    In = 1,
    Out = 2,
}

public sealed record HistoryFilter(DateTimeOffset? FromUtc, DateTimeOffset? ToUtc, Direction? Direction);

public sealed record TransactionView(
    long Id, DateTimeOffset Date, string Description, decimal Amount, decimal BalanceAfter, string? Reference, Guid TransferId);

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
