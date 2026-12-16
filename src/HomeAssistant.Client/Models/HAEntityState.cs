using System.Text.Json;
using System.Text.Json.Serialization;

namespace HomeAssistant.Client.Models;

/// <summary>The state of an entity.</summary>
/// <param name="EntityId">The entity id, e.g. <c>light.kitchen</c>.</param>
/// <param name="State">The state, always a string (<c>on</c>, <c>21.5</c>, <c>unavailable</c>, <c>unknown</c>, ...).</param>
/// <param name="Attributes">The attributes; values and metadata (<c>friendly_name</c>, <c>unit_of_measurement</c>, ...).</param>
/// <param name="LastChanged">When <paramref name="State"/> last changed.</param>
/// <param name="LastUpdated">When the state or any attribute last changed.</param>
/// <param name="LastReported">When the integration last reported the state, even if nothing changed.</param>
/// <param name="Context">The context of the last change.</param>
public sealed record HAEntityState(
    [property: JsonPropertyName("entity_id")] string EntityId,
    [property: JsonPropertyName("state")] string State,
    [property: JsonPropertyName("attributes")] IReadOnlyDictionary<string, JsonElement>? Attributes = null,
    [property: JsonPropertyName("last_changed")] DateTimeOffset? LastChanged = null,
    [property: JsonPropertyName("last_updated")] DateTimeOffset? LastUpdated = null,
    [property: JsonPropertyName("last_reported")] DateTimeOffset? LastReported = null,
    [property: JsonPropertyName("context")] HAContext? Context = null);
