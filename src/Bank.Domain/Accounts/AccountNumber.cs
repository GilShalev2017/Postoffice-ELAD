using System.Security.Cryptography;

namespace Bank.Domain.Accounts;

/// <summary>
/// 10-digit account numbers: 9 random digits plus a Luhn check digit (FR-12, D7).
/// Random, non-sequential numbers make enumeration impractical; the check digit
/// catches most typos before any lookup.
/// </summary>
public static class AccountNumber
{
    public const int Length = 10;

    public static string Generate()
    {
        var digits = new char[Length - 1];
        digits[0] = (char)('1' + RandomNumberGenerator.GetInt32(9)); // no leading zero
        for (var i = 1; i < digits.Length; i++)
        {
            digits[i] = (char)('0' + RandomNumberGenerator.GetInt32(10));
        }

        var body = new string(digits);
        return body + ComputeCheckDigit(body);
    }

    public static bool IsValid(string? value)
    {
        if (value is not { Length: Length } || !value.All(char.IsAsciiDigit))
        {
            return false;
        }

        return ComputeCheckDigit(value[..^1]) == value[^1] - '0';
    }

    /// <summary>Luhn check digit for the given digit string.</summary>
    public static int ComputeCheckDigit(string body)
    {
        var sum = 0;
        var doubleIt = true; // the digit next to the check digit is doubled
        for (var i = body.Length - 1; i >= 0; i--)
        {
            var n = body[i] - '0';
            if (doubleIt)
            {
                n *= 2;
                if (n > 9)
                {
                    n -= 9;
                }
            }

            sum += n;
            doubleIt = !doubleIt;
        }

        return (10 - (sum % 10)) % 10;
    }

    /// <summary>Shows only the last 4 digits, e.g. "******7712".</summary>
    public static string Mask(string number) =>
        number.Length <= 4 ? number : new string('*', number.Length - 4) + number[^4..];
}
