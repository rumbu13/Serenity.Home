using System.Text.Json;
using System.Text.Json.Serialization;
using HomeAssistant.Client.Serialization;

namespace HomeAssistant.Client.Models.Services;

/// <summary>Conditions under which a service field applies to an entity.</summary>
public sealed record HAFieldFilter
{
    /// <summary>Feature bitmasks; the field applies when the entity supports all bits of at least one of them.</summary>
    [JsonPropertyName("supported_features")]
    [JsonConverter(typeof(HALenientInt64ListConverter))]
    public IReadOnlyList<long> SupportedFeatures { get; init; } = [];

    /// <summary>Attribute conditions: the field applies when the entity's attribute has one of the listed values.</summary>
    [JsonPropertyName("attribute")]
    public IReadOnlyDictionary<string, JsonElement>? Attribute { get; init; }

    /// <summary>Whether the field applies to an entity with these supported features.</summary>
    /// <param name="supportedFeatures">The entity's <c>supported_features</c> attribute.</param>
    public bool AppliesTo(long supportedFeatures) =>
        SupportedFeatures.Count == 0 || SupportedFeatures.Any(bits => (supportedFeatures & bits) == bits);
}
