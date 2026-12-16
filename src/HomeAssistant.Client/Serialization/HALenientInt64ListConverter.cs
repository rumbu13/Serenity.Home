using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace HomeAssistant.Client.Serialization;

/// <summary>Reads <c>5</c>, <c>[1, 4]</c> or numeric strings as a list; non-numeric items are ignored.</summary>
internal sealed class HALenientInt64ListConverter : JsonConverter<IReadOnlyList<long>>
{
    public override IReadOnlyList<long> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using JsonDocument document = JsonDocument.ParseValue(ref reader);
        JsonElement element = document.RootElement;

        IEnumerable<JsonElement> items = element.ValueKind == JsonValueKind.Array ? element.EnumerateArray() : [element];
        List<long> values = [];
        foreach (JsonElement item in items)
        {
            if (item.ValueKind == JsonValueKind.Number && item.TryGetInt64(out long number))
            {
                values.Add(number);
            }
            else if (item.ValueKind == JsonValueKind.String && long.TryParse(item.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out number))
            {
                values.Add(number);
            }
        }

        return values;
    }

    public override void Write(Utf8JsonWriter writer, IReadOnlyList<long> value, JsonSerializerOptions options) =>
        JsonSerializer.Serialize(writer, value.ToArray(), options);
}
