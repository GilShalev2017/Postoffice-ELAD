namespace Bank.Application.Abstractions;

/// <summary>
/// Append-only security log (FR-52). The implementation adds the caller's oid, IP address
/// and correlation id, and joins the current database transaction when there is one.
/// Never put tokens or full account numbers in <see cref="AuditEvent.Details"/>.
/// </summary>
public interface IAuditLog
{
    Task WriteAsync(AuditEvent auditEvent, CancellationToken ct);
}

public sealed record AuditEvent(string EventType, string Outcome, object? Details = null);

public static class AuditEventTypes
{
    public const string SignIn = "SignIn";
    public const string CustomerOnboarded = "CustomerOnboarded";
    public const string TransferAttempt = "TransferAttempt";
    public const string RecipientLookup = "RecipientLookup";
    public const string AccessDenied = "AccessDenied";
}
