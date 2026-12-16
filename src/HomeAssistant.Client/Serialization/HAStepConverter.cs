using System.Text.Json;
using System.Text.Json.Serialization;
using HomeAssistant.Client.Models.Services;

namespace HomeAssistant.Client.Serialization;

/// <summary>Reads a step given as <c>1</c>, <c>"1"</c> or <c>"any"</c>. Any other value means no stepping.</summary>
internal sealed class HAStepConverter : JsonConverter<HAStep>
{
    public override HAStep Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        HALenientDoubleConverter.TryRead(ref reader, out double value) && value > 0 ? HAStep.Of(value) : HAStep.Any;

    public override void Write(Utf8JsonWriter writer, HAStep value, JsonSerializerOptions options)
    {
        if (value.Value is { } step)
        {
            writer.WriteNumberValue(step);
        }
        else
        {
            writer.WriteStringValue("any");
        }
    }
}
