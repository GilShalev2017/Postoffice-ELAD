using System.Diagnostics;
using Bank.Infrastructure.Audit;

namespace Bank.Api.Infrastructure;

/// <summary>Caller identity, IP address and trace id for audit rows.</summary>
public sealed class HttpRequestContext(IHttpContextAccessor accessor) : IRequestContext
{
    public string? ExternalId => accessor.HttpContext?.User.FindFirst("oid")?.Value;
    public string? IpAddress => accessor.HttpContext?.Connection.RemoteIpAddress?.ToString();
    public string? CorrelationId => Activity.Current?.TraceId.ToString() ?? accessor.HttpContext?.TraceIdentifier;
}
