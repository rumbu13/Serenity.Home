using System.Text.Json;
using System.Text.Json.Serialization;

namespace HomeAssistant.Client.Models.Services;

/// <summary>The result of a WebSocket <c>call_service</c> command.</summary>
/// <param name="Context">The context of the call; state changes it caused carry this context.</param>
/// <param name="Response">The service response, when it was asked for and the service returns one.</param>
public sealed record HAServiceCallResult(
    [property: JsonPropertyName("context")] HAContext? Context = null,
    [property: JsonPropertyName("response")] JsonElement? Response = null);
