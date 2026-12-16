using System.Text.Json;
using System.Text.Json.Serialization;
using HomeAssistant.Client.Serialization;

namespace HomeAssistant.Client.Models.Services;

/// <summary>The configuration of a selector. Reading it never fails: malformed values are ignored or kept raw.</summary>
public sealed record HASelectorConfig
{
    /// <summary>A configuration with no keys.</summary>
    public static HASelectorConfig Empty { get; } = new();

    /// <summary>Lower bound (number, color_temp, ...). Accepts a number or a numeric string.</summary>
    [JsonPropertyName("min")]
    [JsonConverter(typeof(HALenientDoubleConverter))]
    public double? Min { get; init; }

    /// <summary>Upper bound. Accepts a number or a numeric string.</summary>
    [JsonPropertyName("max")]
    [JsonConverter(typeof(HALenientDoubleConverter))]
    public double? Max { get; init; }

    /// <summary>Step: a number, a numeric string, or <c>"any"</c>. <see langword="null"/> when not given.</summary>
    [JsonPropertyName("step")]
    public HAStep? Step { get; init; }

    /// <summary>Unit of measurement (number selector).</summary>
    [JsonPropertyName("unit_of_measurement")]
    public string? UnitOfMeasurement { get; init; }

    /// <summary>Unit (color_temp selector: <c>kelvin</c> or <c>mired</c>).</summary>
    [JsonPropertyName("unit")]
    public string? Unit { get; init; }

    /// <summary>Allowed values (select and similar selectors). Accepts plain strings or <c>{"value", "label"}</c> objects.</summary>
    [JsonPropertyName("options")]
    public IReadOnlyList<HASelectOption>? Options { get; init; }

    /// <summary>Whether several values can be given.</summary>
    [JsonPropertyName("multiple")]
    [JsonConverter(typeof(HALenientBoolConverter))]
    public bool Multiple { get; init; }

    /// <summary>Whether values outside <see cref="Options"/> are allowed.</summary>
    [JsonPropertyName("custom_value")]
    [JsonConverter(typeof(HALenientBoolConverter))]
    public bool CustomValue { get; init; }

    /// <summary>The display mode (<c>box</c>, <c>slider</c>, <c>dropdown</c>, <c>list</c>, ...).</summary>
    [JsonPropertyName("mode")]
    public string? Mode { get; init; }

    /// <summary>The fixed value of a <c>constant</c> selector.</summary>
    [JsonPropertyName("value")]
    public JsonElement? Value { get; init; }

    /// <summary>Every key without a typed property above.</summary>
    [JsonExtensionData]
    public IDictionary<string, JsonElement>? Other { get; init; }
}
