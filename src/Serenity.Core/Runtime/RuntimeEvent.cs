namespace Serenity.Runtime;

/// <summary>Something the runtime dispatches: a property change or a provider event.</summary>
/// <param name="ThingId">The Thing's id.</param>
/// <param name="Timestamp">When the runtime saw it.</param>
public abstract record RuntimeEvent(string ThingId, DateTimeOffset Timestamp);

/// <summary>A property's value or status changed.</summary>
/// <param name="ThingId">The Thing's id.</param>
/// <param name="Property">The property name.</param>
/// <param name="Old">The previous value.</param>
/// <param name="New">The new value.</param>
/// <param name="Timestamp">When the runtime saw it.</param>
public sealed record PropertyChanged(string ThingId, string Property, ThingValue Old, ThingValue New, DateTimeOffset Timestamp)
    : RuntimeEvent(ThingId, Timestamp);

/// <summary>Marks a point in the queue: completed when everything queued before it has been dispatched.</summary>
internal sealed record DispatchBarrier(TaskCompletionSource Reached, DateTimeOffset Timestamp) : RuntimeEvent(string.Empty, Timestamp);

/// <summary>A provider raised an event.</summary>
/// <param name="ThingId">The Thing's id.</param>
/// <param name="Name">The event name.</param>
/// <param name="Payload">The payload in neutral form, or <see langword="null"/>.</param>
/// <param name="Timestamp">When the runtime saw it.</param>
public sealed record EventRaised(string ThingId, string Name, object? Payload, DateTimeOffset Timestamp)
    : RuntimeEvent(ThingId, Timestamp);
