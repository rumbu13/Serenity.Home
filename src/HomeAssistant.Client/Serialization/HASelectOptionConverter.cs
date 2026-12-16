using System.Text.Json;
using System.Text.Json.Serialization;
using HomeAssistant.Client.Models.Services;

namespace HomeAssistant.Client.Serialization;

/// <summary>Reads an option given as <c>"a"</c> or as <c>{"value": "a", "label": "A"}</c>.</summary>
internal sealed class HASelectOptionConverter : JsonConverter<HASelectOption>
{
    public override HASelectOption Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using JsonDocument document = JsonDocument.ParseValue(ref reader);
        JsonElement option = document.RootElement;

        if (option.ValueKind == JsonValueKind.Object)
        {
            string value = option.TryGetProperty("value", out JsonElement v) ? Text(v) : string.Empty;
            string label = option.TryGetProperty("label", out JsonElement l) ? Text(l) : value;
            return new HASelectOption(value, label);
        }

        string text = Text(option);
        return new HASelectOption(text, text);
    }

    public override void Write(Utf8JsonWriter writer, HASelectOption value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WriteString("value", value.Value);
        writer.WriteString("label", value.Label);
        writer.WriteEndObject();
    }

    private static string Text(JsonElement element) =>
        element.ValueKind == JsonValueKind.String ? element.GetString() ?? string.Empty : element.GetRawText();
}
