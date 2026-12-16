namespace HomeAssistant.Client;

/// <summary>Data for <see cref="IHAClient.ConnectionStateChanged"/>.</summary>
/// <param name="state">The new state.</param>
/// <param name="isReconnect">
/// <see langword="true"/> when <paramref name="state"/> is <see cref="HAConnectionState.Connected"/> after an earlier
/// connection was lost. State changes may have been missed in between, so consumers should resync.
/// </param>
public sealed class HAConnectionStateChangedEventArgs(HAConnectionState state, bool isReconnect) : EventArgs
{
    /// <summary>The new state.</summary>
    public HAConnectionState State { get; } = state;

    /// <summary>Whether this is a reconnection after a lost connection.</summary>
    public bool IsReconnect { get; } = isReconnect;
}
