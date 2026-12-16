using System.Text.Json;
using System.Text.Json.Serialization;

namespace HomeAssistant.Client.Models;

/// <summary>A trigger a device offers, as returned by <c>device_automation/trigger/list</c>.</summary>
/// <param name="Platform">Always <c>device</c>.</param>
/// <param name="Domain">The integration that provides the trigger, e.g. <c>zha</c>, <c>mqtt</c>.</param>
/// <param name="DeviceId">The device id.</param>
/// <param name="Type">The trigger type, e.g. <c>remote_button_short_press</c>, <c>turned_on</c>.</param>
/// <param name="Subtype">The trigger subtype, e.g. <c>button_1</c>, if any.</param>
/// <param name="EntityId">The entity the trigger is about, if any.</param>
/// <param name="Metadata">Extra metadata, e.g. whether the trigger is for a secondary entity.</param>
/// <param name="ExtensionData">Any other keys; pass them back unchanged when subscribing to this trigger.</param>
public sealed record HADeviceTrigger(
    [property: JsonPropertyName("platform")] string Platform,
    [property: JsonPropertyName("domain")] string Domain,
    [property: JsonPropertyName("device_id")] string DeviceId,
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("subtype")] string? Subtype = null,
    [property: JsonPropertyName("entity_id")] string? EntityId = null,
    [property: JsonPropertyName("metadata")] JsonElement? Metadata = null,
    [property: JsonExtensionData] IDictionary<string, JsonElement>? ExtensionData = null);
