using System.Text.Json;
using Bank.Application.Abstractions;
using Bank.Infrastructure.Persistence;

namespace Bank.Infrastructure.Audit;

/// <summary>
/// Writes audit rows through the shared DbContext. Inside a transaction the row is saved
/// with the transfer, so both commit or neither does; outside one it is saved at once.
/// </summary>
internal sealed class SqlAuditLog(BankDbContext db, IRequestContext request, IClock clock) : IAuditLog
{
    public async Task WriteAsync(AuditEvent auditEvent, CancellationToken ct)
    {
        db.AuditEvents.Add(new AuditEventRecord
        {
            ExternalId = request.ExternalId,
            EventType = auditEvent.EventType,
            Outcome = auditEvent.Outcome,
            IpAddress = request.IpAddress,
            CorrelationId = request.CorrelationId,
            Details = auditEvent.Details is null ? null : JsonSerializer.Serialize(auditEvent.Details),
            CreatedAt = clock.UtcNow,
        });

        if (db.Database.CurrentTransaction is null)
        {
            await db.SaveChangesAsync(ct);
        }
    }
}
