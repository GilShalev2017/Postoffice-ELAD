using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Bank.Api.Infrastructure;

/// <summary>
/// Money in JSON is a string with 2 decimals, e.g. "1500.00", so JavaScript never sees a float (AD4).
/// Reading accepts a string or a number and keeps every digit, so "10.005" reaches validation unrounded.
/// </summary>
public sealed class MoneyJsonConverter : JsonConverter<decimal>
{
    public override decimal Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Number)
        {
            return reader.GetDecimal();
        }

        if (reader.TokenType == JsonTokenType.String
            && decimal.TryParse(reader.GetString(), NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
                CultureInfo.InvariantCulture, out var value))
        {
            return value;
        }

        throw new JsonException("Amount must be a decimal string such as \"150.00\".");
    }

    public override void Write(Utf8JsonWriter writer, decimal value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.ToString("0.00", CultureInfo.InvariantCulture));
}
