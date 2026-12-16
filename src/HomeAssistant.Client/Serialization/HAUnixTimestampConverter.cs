using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace HomeAssistant.Client.Serialization;

/// <summary>
/// Reads registry timestamps, sent as Unix seconds with a fraction (<c>1734300000.123</c>). <c>0</c> (entries older than
/// the field) and anything unreadable read as <see langword="null"/>.
/// </summary>
internal sealed class HAUnixTimestampConverter : JsonConverter<DateTimeOffset?>
{
    public override DateTimeOffset? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String
            && DateTimeOffset.TryParse(reader.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out DateTimeOffset parsed))
        {
            return parsed;
        }

        return HALenientDoubleConverter.TryRead(ref reader, out double seconds) && seconds > 0
            ? DateTimeOffset.FromUnixTimeMilliseconds((long)Math.Round(seconds * 1000))
            : null;
    }

    public override void Write(Utf8JsonWriter writer, DateTimeOffset? value, JsonSerializerOptions options)
    {
        if (value is { } timestamp)
        {
            writer.WriteNumberValue(timestamp.ToUnixTimeMilliseconds() / 1000.0);
        }
        else
        {
            writer.WriteNullValue();
        }
    }
}
