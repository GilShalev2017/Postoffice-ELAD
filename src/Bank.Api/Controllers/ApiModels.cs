namespace Bank.Api.Controllers;

public sealed record MeResponse(Guid Id, string DisplayName);

public sealed record CreateTransferRequest(
    Guid SourceAccountId, string? DestinationAccountNumber, decimal Amount, string? Currency, string? Reference);
