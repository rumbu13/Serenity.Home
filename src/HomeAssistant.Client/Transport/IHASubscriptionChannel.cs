using System.Text.Json;

namespace HomeAssistant.Client.Transport;

/// <summary>The side of a subscription the WebSocket client talks to: what to (re)send and where events go.</summary>
internal interface IHASubscriptionChannel
{
    /// <summary>The client-side id; stable across reconnects.</summary>
    string SubscriptionId { get; }

    /// <summary>The message id Home Assistant uses for this subscription's events; <see langword="null"/> while not subscribed.</summary>
    long? ServerId { get; set; }

    /// <summary>The subscribe command, e.g. <c>subscribe_events</c>.</summary>
    string CommandType { get; }

    /// <summary>The subscribe command's fields.</summary>
    Dictionary<string, object?> Payload { get; }

    /// <summary>Delivers an event payload to the reader.</summary>
    void Publish(JsonElement eventPayload);

    /// <summary>Ends enumeration for the reader.</summary>
    void Complete();
}
