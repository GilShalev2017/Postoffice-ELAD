namespace Bank.Domain.Customers;

/// <summary>Our business record for a person, linked 1:1 to an Entra identity (oid).</summary>
public sealed class Customer
{
    private Customer()
    {
        // Used by EF Core.
    }

    public Guid Id { get; private set; }

    /// <summary>The Entra External ID object id (oid claim).</summary>
    public string ExternalId { get; private set; } = string.Empty;

    public string DisplayName { get; private set; } = string.Empty;

    /// <summary>True for the bank's own system customer that owns the equity accounts.</summary>
    public bool IsSystem { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static Customer Register(string externalId, string displayName, DateTimeOffset now, bool isSystem = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(externalId);

        return new Customer
        {
            Id = Guid.NewGuid(),
            ExternalId = externalId,
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? "Customer" : displayName.Trim(),
            IsSystem = isSystem,
            CreatedAt = now,
        };
    }
}
