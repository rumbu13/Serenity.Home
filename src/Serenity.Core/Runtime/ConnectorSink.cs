using System.Collections.Concurrent;

namespace Serenity.Runtime;

/// <summary>One connector's sink: applies values to the store and queues the changes for dispatch.</summary>
internal sealed class ConnectorSink(SerenityRuntime runtime) : IThingSink
{
    private readonly ConcurrentDictionary<string, byte> _reported = new(StringComparer.Ordinal);
    private readonly TaskCompletionSource _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Completes when the connector's first full load is done.</summary>
    public Task ReadyTask => _ready.Task;

    public void Ready() => _ready.TrySetResult();

    public void Report(string thingId, IEnumerable<KeyValuePair<string, ThingValue>> values)
    {
        _reported.TryAdd(thingId, 0);
        runtime.Publish(runtime.State.Apply(thingId, values, runtime.Now));
    }

    public void SetUnavailable(string thingId) => runtime.Publish(runtime.State.MarkUnavailable(thingId, runtime.Now));

    public void SetAllUnavailable()
    {
        DateTimeOffset now = runtime.Now;
        runtime.Publish([.. _reported.Keys.SelectMany(id => runtime.State.MarkUnavailable(id, now))]);
    }

    public void Raise(string thingId, string eventName, object? payload = null) =>
        runtime.Publish([new EventRaised(thingId, eventName, payload, runtime.Now)]);
}
