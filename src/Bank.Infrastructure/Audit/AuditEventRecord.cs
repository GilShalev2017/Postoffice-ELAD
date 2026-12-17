namespace Bank.Infrastructure.Audit;

/// <summary>Row in the append-only AuditEvents table (D10, FR-52).</summary>
public sealed class AuditEventRecord
{
    public long Id { get; set; }
    public string? ExternalId { get; set; }
    public string EventType { get; set; } = string.Empty;
    public string Outcome { get; set; } = string.Empty;
    public string? IpAddress { get; set; }
    public string? CorrelationId { get; set; }
    public string? Details { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
