using System.Buffers;
using System.Collections.Concurrent;
using System.IO.Pipelines;
using System.Net.WebSockets;
using System.Text.Json;
using HomeAssistant.Client.Configuration;
using HomeAssistant.Client.Models;
using HomeAssistant.Client.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace HomeAssistant.Client.Transport;

/// <summary>
/// <see cref="IHAClient"/> over the Home Assistant WebSocket API (<c>/api/websocket</c>).
/// </summary>
/// <remarks>
/// <para>
/// Incoming frames are written to a <see cref="Pipe"/> with a record separator (<c>0x1E</c>) after each WebSocket message,
/// so the reader splits on exact message boundaries; a malformed message is logged and skipped without affecting the rest.
/// </para>
/// <para>
/// Every command gets a message id; results, pongs and subscription events are matched by that id. Commands time out
/// after <see cref="HAOptions.CommandTimeout"/>, and a heartbeat detects connections that look open but are dead. After the
/// first successful connection, a background loop reconnects with exponential backoff and restores all subscriptions.
/// </para>
/// </remarks>
public sealed partial class HAWebSocketClient : IHAClient
{
    // Separates WebSocket messages in the pipe. It cannot occur in JSON text: control characters must be escaped in strings.
    private const byte MessageSeparator = 0x1E;

    private readonly HAOptions _options;
    private readonly ILogger<HAWebSocketClient> _logger;
    private readonly ConcurrentDictionary<long, HAPendingCommand> _pendingCommands = new();
    private readonly ConcurrentDictionary<string, IHASubscriptionChannel> _subscriptions = new();
    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private readonly SemaphoreSlim _connectLock = new(1, 1);
    private readonly CancellationTokenSource _disposeCts = new();

    private ClientWebSocket? _socket;
    private Task? _receiveLoopTask;
    private Task? _reconnectLoopTask;
    private long _nextMessageId;
    private volatile bool _disposed;
    private volatile HAConnectionState _connectionState = HAConnectionState.Disconnected;
    private bool _hasConnected;

    /// <summary>Creates the client. It does not connect until first used or <see cref="ConnectAsync"/> is called.</summary>
    /// <param name="options">Connection options.</param>
    /// <param name="restClient">The REST client exposed as <see cref="Rest"/>.</param>
    /// <param name="supervisorClient">The Supervisor client exposed as <see cref="Supervisor"/>.</param>
    /// <param name="logger">The logger.</param>
    public HAWebSocketClient(
        IOptions<HAOptions> options,
        IHARestClient restClient,
        IHASupervisorClient supervisorClient,
        ILogger<HAWebSocketClient> logger)
    {
        ArgumentNullException.ThrowIfNull(options);
        _options = options.Value;
        Rest = restClient;
        Supervisor = supervisorClient;
        _logger = logger;
    }

    /// <inheritdoc/>
    public IHARestClient Rest { get; }

    /// <inheritdoc/>
    public IHASupervisorClient Supervisor { get; }

    /// <inheritdoc/>
    public HAConnectionState ConnectionState => _connectionState;

    /// <inheritdoc/>
    public event EventHandler<HAConnectionStateChangedEventArgs>? ConnectionStateChanged;

    /// <inheritdoc/>
    public async ValueTask ConnectAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_socket is { State: WebSocketState.Open })
        {
            return;
        }

        await ConnectOnceAsync(cancellationToken).ConfigureAwait(false);

        _reconnectLoopTask ??= Task.Run(() => MonitorAndReconnectAsync(_disposeCts.Token), CancellationToken.None);
    }

    /// <inheritdoc/>
    public async ValueTask<JsonElement> SendCommandAsync(
        string commandType,
        object? payload = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(commandType);

        await ConnectAsync(cancellationToken).ConfigureAwait(false);

        (_, JsonElement result) = await SendAndWaitAsync(commandType, ToFields(payload), cancellationToken).ConfigureAwait(false);
        return result;
    }

    /// <inheritdoc/>
    public async ValueTask<TResult> SendCommandAsync<TResult>(
        string commandType,
        object? payload = null,
        CancellationToken cancellationToken = default)
    {
        JsonElement result = await SendCommandAsync(commandType, payload, cancellationToken).ConfigureAwait(false);

        if (result.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null)
        {
            throw new InvalidOperationException($"Home Assistant returned no result for '{commandType}'.");
        }

        return result.Deserialize<TResult>(HAJson.SerializerOptions)
            ?? throw new InvalidOperationException($"Failed to deserialize the '{commandType}' result into {typeof(TResult).Name}.");
    }

    /// <inheritdoc/>
    public IHASubscription<HAEvent> SubscribeEvents(
        string? eventType = null,
        CancellationToken cancellationToken = default)
    {
        Dictionary<string, object?> payload = [];
        if (!string.IsNullOrWhiteSpace(eventType))
        {
            payload["event_type"] = eventType;
        }

        return CreateSubscription(
            "subscribe_events",
            payload,
            static e => e.Deserialize<HAEvent>(HAJson.SerializerOptions)!,
            cancellationToken);
    }

    /// <inheritdoc/>
    public IHASubscription<HAStateChangedEvent> SubscribeStateChanges(CancellationToken cancellationToken = default) =>
        CreateSubscription(
            "subscribe_events",
            new Dictionary<string, object?> { ["event_type"] = "state_changed" },
            static e => e.GetProperty("data").Deserialize<HAStateChangedEvent>(HAJson.SerializerOptions)!,
            cancellationToken);

    /// <inheritdoc/>
    public IHASubscription<HATriggerEvent> SubscribeTrigger(
        object trigger,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(trigger);

        return CreateSubscription(
            "subscribe_trigger",
            new Dictionary<string, object?> { ["trigger"] = trigger },
            static e => e.Deserialize<HATriggerEvent>(HAJson.SerializerOptions)!,
            cancellationToken);
    }

    /// <summary>Unsubscribes everything, closes the connection and stops reconnecting.</summary>
    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        await _disposeCts.CancelAsync().ConfigureAwait(false);

        foreach (IHASubscriptionChannel subscription in _subscriptions.Values)
        {
            subscription.Complete();
        }

        _subscriptions.Clear();

        if (_socket is { } socket)
        {
            try
            {
                // Bounded: a peer that never answers the close handshake must not block disposal.
                using CancellationTokenSource closeCts = new(TimeSpan.FromSeconds(2));
                await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "Disposing client", closeCts.Token).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is WebSocketException or OperationCanceledException or ObjectDisposedException)
            {
                // The connection is going away anyway.
            }

            socket.Dispose();
        }

        await WaitQuietlyAsync(_receiveLoopTask).ConfigureAwait(false);
        await WaitQuietlyAsync(_reconnectLoopTask).ConfigureAwait(false);

        FailPendingCommands("The client was disposed.");
        _sendLock.Dispose();
        _connectLock.Dispose();
        _disposeCts.Dispose();
    }

    private static async Task WaitQuietlyAsync(Task? task)
    {
        if (task is null)
        {
            return;
        }

        try
        {
            await task.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
        }
    }

    private static Dictionary<string, object?> ToFields(object? payload)
    {
        Dictionary<string, object?> fields = [];
        if (payload is null)
        {
            return fields;
        }

        JsonElement element = JsonSerializer.SerializeToElement(payload, HAJson.SerializerOptions);
        if (element.ValueKind != JsonValueKind.Object)
        {
            throw new ArgumentException("The payload must serialize to a JSON object.", nameof(payload));
        }

        foreach (JsonProperty property in element.EnumerateObject())
        {
            fields[property.Name] = property.Value.Clone();
        }

        return fields;
    }

    // ---- connection -------------------------------------------------------------------------------------------------

    // Serialized so that concurrent callers and the reconnect loop never open two sockets.
    private async ValueTask ConnectOnceAsync(CancellationToken cancellationToken)
    {
        await _connectLock.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            if (_socket is { State: WebSocketState.Open })
            {
                return;
            }

            SetConnectionState(HAConnectionState.Connecting, isReconnect: false);

            using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            if (_options.CommandTimeout > TimeSpan.Zero)
            {
                timeoutCts.CancelAfter(_options.CommandTimeout);
            }

            try
            {
                await ConnectAndAuthenticateAsync(timeoutCts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested && timeoutCts.IsCancellationRequested)
            {
                throw new TimeoutException($"Connecting to Home Assistant did not complete within {_options.CommandTimeout}.");
            }
        }
        catch
        {
            SetConnectionState(HAConnectionState.Disconnected, isReconnect: false);
            throw;
        }
        finally
        {
            _connectLock.Release();
        }

        // Raised outside the lock, so handlers may send commands (e.g. resync states) right away.
        bool isReconnect = _hasConnected;
        _hasConnected = true;
        SetConnectionState(HAConnectionState.Connected, isReconnect);
    }

    private async Task ConnectAndAuthenticateAsync(CancellationToken cancellationToken)
    {
        ClientWebSocket socket = new();

        try
        {
            await socket.ConnectAsync(BuildWebSocketUri(_options.BaseUri), cancellationToken).ConfigureAwait(false);

            string? greeting = await ReceiveTypeAsync(socket, cancellationToken).ConfigureAwait(false);
            if (greeting != "auth_required")
            {
                throw new InvalidOperationException($"Unexpected Home Assistant WebSocket greeting: '{greeting}'.");
            }

            byte[] auth = JsonSerializer.SerializeToUtf8Bytes(new { type = "auth", access_token = _options.AccessToken }, HAJson.SerializerOptions);
            await socket.SendAsync(auth, WebSocketMessageType.Text, endOfMessage: true, cancellationToken).ConfigureAwait(false);

            string? reply = await ReceiveTypeAsync(socket, cancellationToken).ConfigureAwait(false);
            if (reply != "auth_ok")
            {
                throw new UnauthorizedAccessException($"Home Assistant rejected the access token ('{reply}').");
            }
        }
        catch
        {
            socket.Dispose(); // don't leak a half-open socket when authentication fails
            throw;
        }

        _socket?.Dispose();
        _socket = socket;

        Pipe pipe = new();
        _receiveLoopTask = Task.WhenAll(
            PumpSocketToPipeAsync(socket, pipe.Writer, _disposeCts.Token),
            ReadPipeMessagesAsync(socket, pipe.Reader, _disposeCts.Token));

        await ResubscribeAllAsync(cancellationToken).ConfigureAwait(false);

        _ = Task.Run(() => HeartbeatAsync(socket, _disposeCts.Token), CancellationToken.None);
    }

    // Reads one complete WebSocket message (it may span several frames) and returns its "type".
    private static async Task<string?> ReceiveTypeAsync(ClientWebSocket socket, CancellationToken cancellationToken)
    {
        ArrayBufferWriter<byte> message = new();
        ValueWebSocketReceiveResult result;

        do
        {
            result = await socket.ReceiveAsync(message.GetMemory(4096), cancellationToken).ConfigureAwait(false);
            if (result.MessageType == WebSocketMessageType.Close)
            {
                throw new WebSocketException("Home Assistant closed the connection during authentication.");
            }

            message.Advance(result.Count);
        }
        while (!result.EndOfMessage);

        using JsonDocument document = JsonDocument.Parse(message.WrittenMemory);
        return document.RootElement.TryGetProperty("type", out JsonElement type) ? type.GetString() : null;
    }

    private async Task MonitorAndReconnectAsync(CancellationToken cancellationToken)
    {
        int attempt = 0;

        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                await WaitQuietlyAsync(_receiveLoopTask).ConfigureAwait(false);

                if (_socket is { State: WebSocketState.Open })
                {
                    await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken).ConfigureAwait(false);
                    continue;
                }

                attempt++;
                TimeSpan delay = ComputeBackoff(attempt);
                LogReconnecting(_logger, attempt, delay);
                await Task.Delay(delay, cancellationToken).ConfigureAwait(false);

                await ConnectOnceAsync(cancellationToken).ConfigureAwait(false);

                attempt = 0;
                LogReconnected(_logger);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                LogReconnectAttemptFailed(_logger, attempt, ex);
            }
        }
    }

    // A connection can look open while the peer is gone (HA restarted, NAT timeout, network blip).
    // Without traffic the receive loop would wait forever, so ping regularly and drop the socket when no pong arrives.
    private async Task HeartbeatAsync(ClientWebSocket socket, CancellationToken cancellationToken)
    {
        if (_options.HeartbeatInterval <= TimeSpan.Zero)
        {
            return;
        }

        using PeriodicTimer timer = new(_options.HeartbeatInterval);

        try
        {
            while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false)
                && ReferenceEquals(_socket, socket)
                && socket.State == WebSocketState.Open)
            {
                using CancellationTokenSource pongCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                pongCts.CancelAfter(_options.HeartbeatTimeout);

                try
                {
                    await SendAndWaitAsync("ping", [], pongCts.Token).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is TimeoutException || (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested))
                {
                    LogHeartbeatTimedOut(_logger, _options.HeartbeatTimeout);
                    socket.Abort(); // ends the receive loop; the reconnect loop takes over
                    return;
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (WebSocketException)
        {
            // The connection is already gone; the reconnect loop handles it.
        }
    }

    private void SetConnectionState(HAConnectionState state, bool isReconnect)
    {
        if (_connectionState == state)
        {
            return;
        }

        _connectionState = state;

        try
        {
            ConnectionStateChanged?.Invoke(this, new HAConnectionStateChangedEventArgs(state, isReconnect));
        }
#pragma warning disable CA1031 // A failing handler must not break the connection loops.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogConnectionStateHandlerFailed(_logger, ex, state);
        }
    }

    private TimeSpan ComputeBackoff(int attempt)
    {
        double exponent = Math.Min(attempt - 1, 20);
        double rawMs = _options.ReconnectBaseDelay.TotalMilliseconds * Math.Pow(2, exponent);
        double cappedMs = Math.Min(rawMs, _options.ReconnectMaxDelay.TotalMilliseconds);
#pragma warning disable CA5394 // Jitter does not need a cryptographic random source.
        double jitter = ((Random.Shared.NextDouble() * 2.0) - 1.0) * _options.ReconnectJitterFactor;
#pragma warning restore CA5394
        return TimeSpan.FromMilliseconds(Math.Max(_options.ReconnectBaseDelay.TotalMilliseconds, cappedMs * (1.0 + jitter)));
    }

    private static Uri BuildWebSocketUri(Uri baseUri)
    {
        UriBuilder builder = new(baseUri)
        {
            Scheme = baseUri.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase) ? "wss" : "ws",
            Path = "/api/websocket",
        };

        return builder.Uri;
    }

    // ---- receiving --------------------------------------------------------------------------------------------------

    private async Task PumpSocketToPipeAsync(ClientWebSocket socket, PipeWriter writer, CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested && socket.State == WebSocketState.Open)
            {
                ValueWebSocketReceiveResult result = await socket.ReceiveAsync(writer.GetMemory(4096), cancellationToken).ConfigureAwait(false);

                if (result.MessageType == WebSocketMessageType.Close)
                {
                    break;
                }

                writer.Advance(result.Count);

                if (result.EndOfMessage)
                {
                    writer.GetSpan(1)[0] = MessageSeparator;
                    writer.Advance(1);
                }

                FlushResult flush = await writer.FlushAsync(cancellationToken).ConfigureAwait(false);
                if (flush.IsCompleted || flush.IsCanceled)
                {
                    break;
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception ex) when (ex is WebSocketException or IOException or ObjectDisposedException)
        {
            LogReceiveLoopFaulted(_logger, ex);
        }
        finally
        {
            await writer.CompleteAsync().ConfigureAwait(false);
        }
    }

    private async Task ReadPipeMessagesAsync(ClientWebSocket socket, PipeReader reader, CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                ReadResult read = await reader.ReadAsync(cancellationToken).ConfigureAwait(false);
                ReadOnlySequence<byte> buffer = read.Buffer;

                while (buffer.PositionOf(MessageSeparator) is { } end)
                {
                    Dispatch(buffer.Slice(0, end));
                    buffer = buffer.Slice(buffer.GetPosition(1, end));
                }

                reader.AdvanceTo(buffer.Start, buffer.End);

                if (read.IsCompleted)
                {
                    break;
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        finally
        {
            await reader.CompleteAsync().ConfigureAwait(false);

            foreach (IHASubscriptionChannel subscription in _subscriptions.Values)
            {
                subscription.ServerId = null;
            }

            FailPendingCommands("The WebSocket connection closed before a response arrived.");

            // Only the current connection reports the state; a stale loop finishing late must not.
            if (ReferenceEquals(_socket, socket) && !_disposed)
            {
                SetConnectionState(HAConnectionState.Disconnected, isReconnect: false);
            }
        }
    }

    // One malformed or unexpected message must not take the connection down.
    private void Dispatch(ReadOnlySequence<byte> message)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(message);
            JsonElement root = document.RootElement;

            if (!root.TryGetProperty("id", out JsonElement idElement) || !idElement.TryGetInt64(out long id))
            {
                return;
            }

            switch (root.TryGetProperty("type", out JsonElement type) ? type.GetString() : null)
            {
                case "result":
                    CompleteResult(id, root);
                    break;

                case "pong":
                    if (_pendingCommands.TryRemove(id, out HAPendingCommand? pong))
                    {
                        pong.Completion.TrySetResult(default);
                    }

                    break;

                case "event":
                    JsonElement payload = root.TryGetProperty("event", out JsonElement e) ? e.Clone() : default;
                    foreach (IHASubscriptionChannel subscription in _subscriptions.Values)
                    {
                        if (subscription.ServerId == id)
                        {
                            subscription.Publish(payload);
                        }
                    }

                    break;
            }
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            LogDispatchFailed(_logger, ex);
        }
    }

    private void CompleteResult(long id, JsonElement root)
    {
        if (!_pendingCommands.TryRemove(id, out HAPendingCommand? pending))
        {
            return; // timed out or cancelled meanwhile
        }

        if (root.TryGetProperty("success", out JsonElement success) && success.ValueKind == JsonValueKind.True)
        {
            pending.Completion.TrySetResult(root.TryGetProperty("result", out JsonElement result) ? result.Clone() : default);
            return;
        }

        string code = "unknown_error";
        string message = "Unknown Home Assistant error.";
        if (root.TryGetProperty("error", out JsonElement error) && error.ValueKind == JsonValueKind.Object)
        {
            code = error.TryGetProperty("code", out JsonElement c) ? c.GetString() ?? code : code;
            message = error.TryGetProperty("message", out JsonElement m) ? m.GetString() ?? message : message;
        }

        pending.Completion.TrySetException(new HACommandException(pending.CommandType, code, message));
    }

    // ---- sending ----------------------------------------------------------------------------------------------------

    // Sends one message and waits for its result (or pong). The pending entry is always removed,
    // whether the command succeeds, fails, is cancelled or times out.
    private async ValueTask<(long MessageId, JsonElement Result)> SendAndWaitAsync(
        string commandType,
        Dictionary<string, object?> fields,
        CancellationToken cancellationToken)
    {
        long messageId = Interlocked.Increment(ref _nextMessageId);
        HAPendingCommand pending = new(commandType);
        _pendingCommands[messageId] = pending;

        Dictionary<string, object?> envelope = new(fields)
        {
            ["id"] = messageId,
            ["type"] = commandType,
        };

        using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        if (_options.CommandTimeout > TimeSpan.Zero)
        {
            timeoutCts.CancelAfter(_options.CommandTimeout);
        }

        try
        {
            await WriteJsonAsync(envelope, timeoutCts.Token).ConfigureAwait(false);
            JsonElement result = await pending.Completion.Task.WaitAsync(timeoutCts.Token).ConfigureAwait(false);
            return (messageId, result);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested && timeoutCts.IsCancellationRequested)
        {
            throw new TimeoutException($"Home Assistant did not answer '{commandType}' within {_options.CommandTimeout}.");
        }
        finally
        {
            _pendingCommands.TryRemove(messageId, out _);
        }
    }

    private async ValueTask WriteJsonAsync(object payload, CancellationToken cancellationToken)
    {
        if (_socket is not { State: WebSocketState.Open } socket)
        {
            throw new WebSocketException("The Home Assistant WebSocket is not connected.");
        }

        byte[] utf8 = JsonSerializer.SerializeToUtf8Bytes(payload, HAJson.SerializerOptions);

        await _sendLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await socket.SendAsync(utf8, WebSocketMessageType.Text, endOfMessage: true, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _sendLock.Release();
        }
    }

    private void FailPendingCommands(string reason)
    {
        foreach (long id in _pendingCommands.Keys)
        {
            if (_pendingCommands.TryRemove(id, out HAPendingCommand? pending))
            {
                pending.Completion.TrySetException(new WebSocketException(reason));
            }
        }
    }

    // ---- subscriptions ----------------------------------------------------------------------------------------------

    private HASubscriptionStream<T> CreateSubscription<T>(
        string commandType,
        Dictionary<string, object?> payload,
        Func<JsonElement, T> extractItem,
        CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        HASubscriptionStream<T> stream = new(
            commandType,
            payload,
            _options.SubscriptionChannelCapacity,
            extractItem,
            EnsureSubscribedAsync,
            UnsubscribeAsync,
            dropped => LogSubscriptionOverflow(_logger, commandType, dropped),
            _disposeCts.Token,
            cancellationToken);

        _subscriptions[stream.SubscriptionId] = stream;
        return stream;
    }

    private async ValueTask EnsureSubscribedAsync(IHASubscriptionChannel subscription, CancellationToken cancellationToken)
    {
        await ConnectAsync(cancellationToken).ConfigureAwait(false);

        if (subscription.ServerId is null)
        {
            (long serverId, _) = await SendAndWaitAsync(subscription.CommandType, subscription.Payload, cancellationToken).ConfigureAwait(false);
            subscription.ServerId = serverId;
        }
    }

    private async Task ResubscribeAllAsync(CancellationToken cancellationToken)
    {
        foreach (IHASubscriptionChannel subscription in _subscriptions.Values)
        {
            (long serverId, _) = await SendAndWaitAsync(subscription.CommandType, subscription.Payload, cancellationToken).ConfigureAwait(false);
            subscription.ServerId = serverId;
        }
    }

    private async ValueTask UnsubscribeAsync(IHASubscriptionChannel subscription)
    {
        _subscriptions.TryRemove(subscription.SubscriptionId, out _);

        if (subscription.ServerId is not { } serverId || _socket is not { State: WebSocketState.Open })
        {
            return;
        }

        try
        {
            // Home Assistant ends every kind of subscription with unsubscribe_events.
            await SendAndWaitAsync("unsubscribe_events", new Dictionary<string, object?> { ["subscription"] = serverId }, _disposeCts.Token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HACommandException or WebSocketException or TimeoutException or OperationCanceledException)
        {
            LogUnsubscribeFailed(_logger, ex, subscription.SubscriptionId);
        }
    }

    // ---- logging ----------------------------------------------------------------------------------------------------

    [LoggerMessage(Level = LogLevel.Warning, Message = "The Home Assistant WebSocket receive loop faulted.")]
    private static partial void LogReceiveLoopFaulted(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to handle a Home Assistant WebSocket message.")]
    private static partial void LogDispatchFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "Reconnecting to Home Assistant (attempt {Attempt}) in {Delay}.")]
    private static partial void LogReconnecting(ILogger logger, int attempt, TimeSpan delay);

    [LoggerMessage(Level = LogLevel.Information, Message = "Reconnected to Home Assistant and restored subscriptions.")]
    private static partial void LogReconnected(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Reconnection attempt {Attempt} failed.")]
    private static partial void LogReconnectAttemptFailed(ILogger logger, int attempt, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "No pong from Home Assistant within {Timeout}; dropping the connection.")]
    private static partial void LogHeartbeatTimedOut(ILogger logger, TimeSpan timeout);

    [LoggerMessage(Level = LogLevel.Warning, Message = "A ConnectionStateChanged handler failed for state {State}.")]
    private static partial void LogConnectionStateHandlerFailed(ILogger logger, Exception exception, HAConnectionState state);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Subscription '{CommandType}' is not read fast enough; {Dropped} items dropped so far.")]
    private static partial void LogSubscriptionOverflow(ILogger logger, string commandType, long dropped);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Failed to unsubscribe '{SubscriptionId}'.")]
    private static partial void LogUnsubscribeFailed(ILogger logger, Exception exception, string subscriptionId);
}
