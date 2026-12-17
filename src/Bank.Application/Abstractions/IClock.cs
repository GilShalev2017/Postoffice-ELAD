namespace Bank.Application.Abstractions;

/// <summary>Injected time source so business-day and limit logic is testable.</summary>
public interface IClock
{
    DateTimeOffset UtcNow { get; }
}
