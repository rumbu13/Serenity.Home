using System.Collections.Concurrent;

namespace Serenity.Things;

/// <summary>
/// Anything in the house model: a device, entity, area, container, service, feed, person. Generated classes derive from
/// <see cref="Thing{TSelf}"/> and expose typed members over the untyped accessors here.
/// </summary>
/// <remarks>Runtime skeleton: values are not bound to providers yet; that comes with the automation phase.</remarks>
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
    protected ThingRegistry Registry { get; }

    /// <summary>Identity and relations, as discovered.</summary>
    protected ThingDefinition Definition { get; }

    /// <summary>Gets a property by name; the same instance on every call.</summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="name">The property name.</param>
    protected ThingProperty<T> GetProperty<T>(string name) =>
        (ThingProperty<T>)_members.GetOrAdd($"p:{name}", static (_, n) => new ThingProperty<T>(n), name);

    /// <summary>Gets an event without payload by name; the same instance on every call.</summary>
    /// <param name="name">The event name.</param>
    protected ThingEvent GetEvent(string name) =>
        (ThingEvent)_members.GetOrAdd($"e:{name}", static (_, n) => new ThingEvent(n), name);

    /// <summary>Gets an event with a payload by name; the same instance on every call.</summary>
    /// <typeparam name="T">The payload type.</typeparam>
    /// <param name="name">The event name.</param>
    protected ThingEvent<T> GetEvent<T>(string name) =>
        (ThingEvent<T>)_members.GetOrAdd($"e:{name}", static (_, n) => new ThingEvent<T>(n), name);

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
}
