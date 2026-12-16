using System.Collections.Concurrent;
using Serenity.Runtime;

namespace Serenity.Things;

/// <summary>
/// Anything in the house model: a device, entity, area, container, service, feed, person. Generated classes derive from
/// <see cref="Thing{TSelf}"/> and expose typed members over the untyped accessors here.
/// </summary>
public abstract class Thing
{
    private readonly ConcurrentDictionary<string, object> _members = new(StringComparer.Ordinal);

    /// <summary>Creates the Thing and registers it.</summary>
    /// <param name="registry">The registry this Thing belongs to.</param>
    /// <param name="definition">Identity and relations, as discovered.</param>
    protected Thing(ThingRegistry registry, ThingDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(definition);

        Registry = registry;
        Definition = definition;
        registry.Add(this);
    }

    /// <summary>The source id, e.g. <c>ha:light.kitchen</c>.</summary>
    public string Id => Definition.Id;

    /// <summary>The display name from the source.</summary>
    public string Name => Definition.Name;

    /// <summary>The kind from the source, e.g. <c>light</c> or <c>sensor.temperature</c>.</summary>
    public string Kind => Definition.Kind;

    /// <summary>Label (or tag) names, e.g. <c>CR2032</c>. Compare with the generated <c>Labels</c> constants.</summary>
    public IReadOnlyList<string> Labels => Definition.Labels;

    /// <summary>The registry this Thing belongs to.</summary>
    protected internal ThingRegistry Registry { get; }

    /// <summary>Raised after any property of this Thing changed (value or status), with neutral values.</summary>
    public event Action<PropertyChanged>? Changed;

    /// <summary>Identity and relations, as discovered.</summary>
    protected ThingDefinition Definition { get; }

    /// <summary>Gets a property by name; the same instance on every call.</summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="name">The property name.</param>
    protected ThingProperty<T> GetProperty<T>(string name) =>
        (ThingProperty<T>)_members.GetOrAdd($"p:{name}", static (_, s) => new ThingProperty<T>(s.Thing, s.Name), (Thing: this, Name: name));

    /// <summary>Gets an event without payload by name; the same instance on every call.</summary>
    /// <param name="name">The event name.</param>
    protected ThingEvent GetEvent(string name) =>
        (ThingEvent)_members.GetOrAdd($"e:{name}", static (_, s) => new ThingEvent(s.Thing, s.Name), (Thing: this, Name: name));

    /// <summary>Gets an event with a payload by name; the same instance on every call.</summary>
    /// <typeparam name="T">The payload type.</typeparam>
    /// <param name="name">The event name.</param>
    protected ThingEvent<T> GetEvent<T>(string name) =>
        (ThingEvent<T>)_members.GetOrAdd($"e:{name}", static (_, s) => new ThingEvent<T>(s.Thing, s.Name), (Thing: this, Name: name));

    /// <summary>Describes a command call; nothing runs until it is executed.</summary>
    /// <param name="command">The command name.</param>
    /// <param name="arguments">The arguments, in parameter order.</param>
    protected CommandCall Call(string command, params object?[] arguments) => new(this, command, arguments);

    /// <summary>The Things this one is related to by <paramref name="relation"/>, e.g. its labels.</summary>
    /// <param name="relation">The relation name, as the source calls it.</param>
    protected IReadOnlyList<Thing> Related(string relation) =>
        [.. Definition.Relations
            .Where(r => r.Name == relation)
            .Select(r => Registry.TryGet(r.Target, out Thing? target) ? target : null)
            .OfType<Thing>()];

    /// <inheritdoc/>
    public override string ToString() => $"{Name} ({Id})";

    /// <summary>Executes a command through the runtime.</summary>
    internal Task ExecuteAsync(CommandCall call, CancellationToken cancellationToken) =>
        Registry.Runtime?.ExecuteAsync(call, cancellationToken)
        ?? throw new InvalidOperationException($"Can't run {call.Command} on {this}: the Serenity runtime isn't running.");

    /// <summary>Hands a change or event to the members that have been used (nothing listens on the others).</summary>
    internal void Dispatch(RuntimeEvent runtimeEvent)
    {
        switch (runtimeEvent)
        {
            case PropertyChanged change:
                if (_members.TryGetValue($"p:{change.Property}", out object? property))
                {
                    ((IChangeTarget)property).Notify(change);
                }

                Changed?.Invoke(change);
                break;

            case EventRaised raised when _members.TryGetValue($"e:{raised.Name}", out object? thingEvent):
                ((IEventTarget)thingEvent).Notify(raised.Payload);
                break;
        }
    }
}
