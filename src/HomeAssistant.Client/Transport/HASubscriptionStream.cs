using System.Text.Json;
using System.Threading.Channels;

namespace HomeAssistant.Client.Transport;

/// <summary>
/// A subscription backed by a bounded channel. Events that arrive before enumeration starts are buffered; when the
/// reader falls behind, the oldest events are dropped and reported.
/// </summary>
/// <typeparam name="T">The item type.</typeparam>
internal sealed class HASubscriptionStream<T> : IHASubscription<T>, IHASubscriptionChannel
{
    private readonly Channel<T> _channel;
    private readonly Func<JsonElement, T> _extractItem;
    private readonly Func<IHASubscriptionChannel, CancellationToken, ValueTask> _ensureSubscribedAsync;
    private readonly Func<IHASubscriptionChannel, ValueTask> _unsubscribeAsync;
    private readonly CancellationToken _clientToken;
    private readonly CancellationToken _callerToken;
    private long _dropped;
    private volatile bool _disposed;

    /// <param name="commandType">The subscribe command.</param>
    /// <param name="payload">The subscribe command's fields.</param>
    /// <param name="capacity">How many items to buffer.</param>
    /// <param name="extractItem">Turns an event payload into an item.</param>
    /// <param name="ensureSubscribedAsync">Subscribes on the server if needed; called when enumeration starts.</param>
    /// <param name="unsubscribeAsync">Unsubscribes on the server; called on dispose.</param>
    /// <param name="onDropped">Called with the total number of dropped items, on the first drop and every 1000th after.</param>
    /// <param name="clientToken">Cancelled when the client is disposed.</param>
    /// <param name="callerToken">The token passed when the subscription was created.</param>
    public HASubscriptionStream(
        string commandType,
        Dictionary<string, object?> payload,
        int capacity,
        Func<JsonElement, T> extractItem,
        Func<IHASubscriptionChannel, CancellationToken, ValueTask> ensureSubscribedAsync,
        Func<IHASubscriptionChannel, ValueTask> unsubscribeAsync,
        Action<long> onDropped,
        CancellationToken clientToken,
        CancellationToken callerToken)
    {
        CommandType = commandType;
        Payload = payload;
        _extractItem = extractItem;
        _ensureSubscribedAsync = ensureSubscribedAsync;
        _unsubscribeAsync = unsubscribeAsync;
        _clientToken = clientToken;
        _callerToken = callerToken;

        _channel = Channel.CreateBounded<T>(
            new BoundedChannelOptions(Math.Max(1, capacity))
            {
                SingleReader = true,
                SingleWriter = false,
                FullMode = BoundedChannelFullMode.DropOldest,
            },
            _ =>
            {
                long dropped = Interlocked.Increment(ref _dropped);
                if (dropped == 1 || dropped % 1000 == 0)
                {
                    onDropped(dropped);
                }
            });
    }

    public string SubscriptionId { get; } = Guid.NewGuid().ToString("N");

    public long? ServerId { get; set; }

    public string CommandType { get; }

    public Dictionary<string, object?> Payload { get; }

    public void Publish(JsonElement eventPayload)
    {
        if (_disposed)
        {
            return;
        }

        T item;
        try
        {
            item = _extractItem(eventPayload);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or KeyNotFoundException)
        {
            return; // an event that doesn't match the expected shape is dropped, not fatal
        }

        _channel.Writer.TryWrite(item);
    }

    public void Complete() => _channel.Writer.TryComplete();

    public async IAsyncEnumerator<T> GetAsyncEnumerator(CancellationToken cancellationToken = default)
    {
        using CancellationTokenSource linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _callerToken, _clientToken);

        await _ensureSubscribedAsync(this, linked.Token).ConfigureAwait(false);

        await foreach (T item in _channel.Reader.ReadAllAsync(linked.Token).ConfigureAwait(false))
        {
            yield return item;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _channel.Writer.TryComplete();
        await _unsubscribeAsync(this).ConfigureAwait(false);
    }
}
