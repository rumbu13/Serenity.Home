using System.Text.Json;
using System.Text.Json.Serialization;
using HomeAssistant.Client.Serialization;

namespace HomeAssistant.Client.Models.Services;

/// <summary>What a service can act on.</summary>
/// <param name="Entity">Entity filters; an entity is a valid target when it matches any of them. Empty filters match any entity.</param>
/// <param name="Device">Device filters, as sent by Home Assistant.</param>
/// <param name="Area">Area filters, as sent by Home Assistant.</param>
public sealed record HATarget(
    [property: JsonPropertyName("entity"), JsonConverter(typeof(HAEntityFilterListConverter))] IReadOnlyList<HAEntityFilter>? Entity = null,
    [property: JsonPropertyName("device")] JsonElement? Device = null,
    [property: JsonPropertyName("area")] JsonElement? Area = null);
