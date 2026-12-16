using System.Text.Json;
using System.Text.Json.Serialization;

namespace HomeAssistant.Client.Models;

/// <summary>An event from the Home Assistant bus.</summary>
/// <param name="EventType">The event type, e.g. <c>state_changed</c>, <c>call_service</c>, <c>zha_event</c>.</param>
/// <param name="Data">The event data; its shape depends on <paramref name="EventType"/>.</param>
/// <param name="Origin">Where the event came from: <c>LOCAL</c> or <c>REMOTE</c>.</param>
/// <param name="TimeFired">When the event was fired.</param>
/// <param name="Context">The context of the event.</param>
public sealed record HAEvent(
    [property: JsonPropertyName("event_type")] string EventType,
    [property: JsonPropertyName("data")] JsonElement? Data = null,
    [property: JsonPropertyName("origin")] string? Origin = null,
    [property: JsonPropertyName("time_fired")] DateTimeOffset? TimeFired = null,
    [property: JsonPropertyName("context")] HAContext? Context = null);
