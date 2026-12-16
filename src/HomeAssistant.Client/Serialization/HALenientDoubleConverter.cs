using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace HomeAssistant.Client.Serialization;

/// <summary>Reads a number or a numeric string (invariant culture); anything else reads as <see langword="null"/>.</summary>
internal sealed class HALenientDoubleConverter : JsonConverter<double?>
{
    public override double? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        TryRead(ref reader, out double value) ? value : null;

    public override void Write(Utf8JsonWriter writer, double? value, JsonSerializerOptions options)
    {
        if (value is { } number)
        {
            writer.WriteNumberValue(number);
        }
        else
        {
            writer.WriteNullValue();
        }
    }

    /// <summary>Reads the current token as a number; consumes and ignores objects and arrays.</summary>
    public static bool TryRead(ref Utf8JsonReader reader, out double value)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.Number:
                return reader.TryGetDouble(out value);
            case JsonTokenType.String:
                return double.TryParse(reader.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
            default:
                reader.Skip();
                value = 0;
                return false;
        }
    }
}
