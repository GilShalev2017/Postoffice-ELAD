namespace Bank.Domain.Customers;

/// <summary>Masks a display name for recipient confirmation (D7), e.g. "Dan Levi" becomes "Dan L***".</summary>
public static class NameMasking
{
    public static string Mask(string displayName)
    {
        var parts = displayName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length switch
        {
            0 => "***",
            1 => parts[0][..1] + "***",
            _ => $"{parts[0]} {parts[^1][..1]}***",
        };
    }
}
