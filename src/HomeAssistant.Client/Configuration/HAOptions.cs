namespace HomeAssistant.Client.Configuration;

/// <summary>Options for the Home Assistant WebSocket and REST clients.</summary>
public sealed class HAOptions
{
    /// <summary>The usual configuration section: <c>HomeAssistant</c>.</summary>
    public const string SectionName = "HomeAssistant";

    /// <summary>The Home Assistant base URL. <c>https</c> uses <c>wss</c> for the WebSocket API.</summary>
    public Uri BaseUri { get; set; } = new("http://homeassistant.local:8123");

    /// <summary>A long-lived access token (Profile → Security). Keep it out of source control.</summary>
    public string AccessToken { get; set; } = string.Empty;

    /// <summary>The first reconnect delay; it doubles on every failed attempt.</summary>
    public TimeSpan ReconnectBaseDelay { get; set; } = TimeSpan.FromSeconds(1);

    /// <summary>The longest reconnect delay.</summary>
    public TimeSpan ReconnectMaxDelay { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>Random variation applied to each reconnect delay, as a fraction (0.2 = ±20 %).</summary>
    public double ReconnectJitterFactor { get; set; } = 0.2;

    /// <summary>Items buffered per subscription. When the reader falls behind, the oldest are dropped.</summary>
    public int SubscriptionChannelCapacity { get; set; } = 256;

    /// <summary>
    /// The longest wait for a command result, and for connecting plus authenticating.
    /// <see cref="TimeSpan.Zero"/> disables the timeout.
    /// </summary>
    public TimeSpan CommandTimeout { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// How often to send a <c>ping</c>, to detect connections that look open but are dead.
    /// <see cref="TimeSpan.Zero"/> disables the heartbeat.
    /// </summary>
    public TimeSpan HeartbeatInterval { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>The longest wait for a <c>pong</c> before the connection is dropped and re-established.</summary>
    public TimeSpan HeartbeatTimeout { get; set; } = TimeSpan.FromSeconds(10);
}
