using System.Text.Json;
using System.Text.Json.Serialization;
using HomeAssistant.Client.Models.Services;

namespace HomeAssistant.Client.Serialization;

/// <summary>Reads a service target's entity filter given as one object (older Home Assistant) or a list of them.</summary>
internal sealed class HAEntityFilterListConverter : JsonConverter<IReadOnlyList<HAEntityFilter>>
{
    public override IReadOnlyList<HAEntityFilter> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using JsonDocument document = JsonDocument.ParseValue(ref reader);
        JsonElement element = document.RootElement;

        IEnumerable<JsonElement> items = element.ValueKind switch
        {
            JsonValueKind.Array => element.EnumerateArray(),
            JsonValueKind.Object => [element],
            _ => [],
        };

        return [.. items.Where(i => i.ValueKind == JsonValueKind.Object).Select(i => i.Deserialize<HAEntityFilter>(options) ?? new HAEntityFilter())];
    }

    public override void Write(Utf8JsonWriter writer, IReadOnlyList<HAEntityFilter> value, JsonSerializerOptions options) =>
        JsonSerializer.Serialize(writer, value.ToArray(), options);
}
