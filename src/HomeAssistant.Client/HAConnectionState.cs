namespace HomeAssistant.Client;

/// <summary>State of the WebSocket connection to Home Assistant.</summary>
public enum HAConnectionState
{
    /// <summary>Not connected. After a first successful connection the client reconnects on its own.</summary>
    Disconnected,

    /// <summary>Connecting and authenticating.</summary>
    Connecting,

    /// <summary>Connected, authenticated, and all subscriptions restored.</summary>
    Connected,
}
