namespace Bank.Infrastructure.Audit;

/// <summary>Who is calling and from where; supplied by the API from the HTTP request.</summary>
public interface IRequestContext
{
    string? ExternalId { get; }
    string? IpAddress { get; }
    string? CorrelationId { get; }
}

/// <summary>Used when there is no HTTP request (design-time tools, background work).</summary>
public sealed class NoRequestContext : IRequestContext
{
    public string? ExternalId => null;
    public string? IpAddress => null;
    public string? CorrelationId => null;
}
