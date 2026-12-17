using System.Diagnostics;
using System.Text.Json;
using Bank.Api.Data;

namespace Bank.Api.Services;

/// <summary>
/// Append-only security log (FR-52). Inside a transaction the row commits with the transfer;
/// outside one it is saved at once. Never put tokens or full account numbers in details.
/// </summary>
public sealed class AuditLog(BankDbContext db, IHttpContextAccessor http, TimeProvider time)
{
    public async Task WriteAsync(string eventType, string outcome, object? details, CancellationToken ct)
    {
        var context = http.HttpContext;
        db.AuditEvents.Add(new AuditEventRecord
        {
            ExternalId = context?.User.FindFirst("oid")?.Value,
            EventType = eventType,
            Outcome = outcome,
            IpAddress = context?.Connection.RemoteIpAddress?.ToString(),
            CorrelationId = Activity.Current?.TraceId.ToString() ?? context?.TraceIdentifier,
            Details = details is null ? null : JsonSerializer.Serialize(details),
            CreatedAt = time.GetUtcNow(),
        });

        if (db.Database.CurrentTransaction is null)
        {
            await db.SaveChangesAsync(ct);
        }
    }
}

public static class AuditEventTypes
{
    public const string CustomerOnboarded = "CustomerOnboarded";
    public const string TransferAttempt = "TransferAttempt";
    public const string RecipientLookup = "RecipientLookup";
    public const string AccessDenied = "AccessDenied";
}
