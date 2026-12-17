namespace Bank.Application.Transfers;

public sealed record CreateTransferCommand(
    Guid IdempotencyKey,
    Guid SourceAccountId,
    string DestinationAccountNumber,
    decimal Amount,
    string Currency,
    string? Reference);
