using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Bank.Application.Transfers;

/// <summary>Hash of the meaningful request fields, so "500" and "500.00" count as the same body.</summary>
public static class RequestHasher
{
    public static byte[] Hash(CreateTransferCommand c)
    {
        var normalised = string.Join(
            '|',
            c.SourceAccountId.ToString("N"),
            c.DestinationAccountNumber.Trim(),
            c.Amount.ToString("0.00", CultureInfo.InvariantCulture),
            c.Currency,
            c.Reference?.Trim() ?? string.Empty);

        return SHA256.HashData(Encoding.UTF8.GetBytes(normalised));
    }
}
