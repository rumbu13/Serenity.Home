using System.Text.Json;
using System.Text.Json.Serialization;

namespace HomeAssistant.Client.Models;

/// <summary>A fired trigger from <see cref="IHAClient.SubscribeTrigger"/>.</summary>
/// <param name="Trigger">The trigger details, as automations see them in the <c>trigger</c> variable.</param>
/// <param name="Variables">All trigger variables.</param>
/// <param name="ExtensionData">Any other keys.</param>
public sealed record HATriggerEvent(
    [property: JsonPropertyName("trigger")] JsonElement? Trigger = null,
    [property: JsonPropertyName("variables")] IReadOnlyDictionary<string, JsonElement>? Variables = null,
    [property: JsonExtensionData] IDictionary<string, JsonElement>? ExtensionData = null);
