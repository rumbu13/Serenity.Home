using System.Text.Json.Serialization;
using HomeAssistant.Client.Serialization;

namespace HomeAssistant.Client.Models.Services;

/// <summary>
/// One entity filter of a service target. An entity matches when every condition that is set matches;
/// an empty filter matches any entity.
/// </summary>
public sealed record HAEntityFilter
{
    /// <summary>Entity domains (<c>light</c>, <c>switch</c>, ...). Accepts a string or a list.</summary>
    [JsonPropertyName("domain")]
    [JsonConverter(typeof(HAStringListConverter))]
    public IReadOnlyList<string> Domain { get; init; } = [];

    /// <summary>Device classes. Accepts a string or a list.</summary>
    [JsonPropertyName("device_class")]
    [JsonConverter(typeof(HAStringListConverter))]
    public IReadOnlyList<string> DeviceClass { get; init; } = [];

    /// <summary>Integrations. Accepts a string or a list.</summary>
    [JsonPropertyName("integration")]
    [JsonConverter(typeof(HAStringListConverter))]
    public IReadOnlyList<string> Integration { get; init; } = [];

    /// <summary>Feature bitmasks; the entity must support all bits of at least one of them.</summary>
    [JsonPropertyName("supported_features")]
    [JsonConverter(typeof(HALenientInt64ListConverter))]
    public IReadOnlyList<long> SupportedFeatures { get; init; } = [];

    /// <summary>Whether an entity matches this filter.</summary>
    /// <param name="domain">The entity's domain.</param>
    /// <param name="deviceClass">The entity's device class, if any.</param>
    /// <param name="integration">The integration that provides the entity, if known.</param>
    /// <param name="supportedFeatures">The entity's <c>supported_features</c> attribute.</param>
    public bool Matches(string domain, string? deviceClass, string? integration, long supportedFeatures) =>
        (Domain.Count == 0 || Domain.Contains(domain))
        && (DeviceClass.Count == 0 || (deviceClass is not null && DeviceClass.Contains(deviceClass)))
        && (Integration.Count == 0 || (integration is not null && Integration.Contains(integration)))
        && (SupportedFeatures.Count == 0 || SupportedFeatures.Any(bits => (supportedFeatures & bits) == bits));
}
