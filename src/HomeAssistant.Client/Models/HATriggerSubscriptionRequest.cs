using System.Text.Json;
using System.Text.Json.Serialization;

namespace HomeAssistant.Client.Models;

/// <summary>A trigger for <see cref="IHAClient.SubscribeTrigger"/>, in the same form as an automation trigger.</summary>
/// <param name="Platform">The trigger platform, e.g. <c>state</c>, <c>device</c>, <c>time</c>.</param>
/// <param name="Id">An optional trigger id, echoed back in the trigger event.</param>
/// <param name="ExtensionData">The platform's other keys, e.g. <c>entity_id</c> and <c>to</c> for a state trigger.</param>
public sealed record HATriggerSubscriptionRequest(
    [property: JsonPropertyName("platform")] string Platform,
    [property: JsonPropertyName("id")] string? Id = null,
    [property: JsonExtensionData] IDictionary<string, JsonElement>? ExtensionData = null);
