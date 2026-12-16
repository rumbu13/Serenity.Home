using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using Serenity.Runtime;

namespace Serenity.Things;

/// <summary>All Things of the model, by id, over one <see cref="StateStore"/>. Things add themselves when created.</summary>
public sealed class ThingRegistry
{
    private readonly ConcurrentDictionary<string, Thing> _things = new(StringComparer.Ordinal);

    /// <summary>Creates a registry with its own, empty state (tools and tests).</summary>
    public ThingRegistry()
        : this(new StateStore())
    {
    }

    /// <summary>Creates a registry over a state store.</summary>
    /// <param name="state">The current values of every property.</param>
    public ThingRegistry(StateStore state)
    {
        ArgumentNullException.ThrowIfNull(state);
        State = state;
    }

    /// <summary>The current values of every property.</summary>
    public StateStore State { get; }

    /// <summary>Every Thing.</summary>
    public IEnumerable<Thing> All => _things.Values;

    /// <summary>The runtime executing commands and automations; <see langword="null"/> until it starts.</summary>
    internal SerenityRuntime? Runtime { get; set; }

    /// <summary>Every Thing of type <typeparamref name="T"/>, e.g. every <c>Light</c> from any area.</summary>
    /// <typeparam name="T">A generated Thing class.</typeparam>
    public IEnumerable<T> OfType<T>()
        where T : Thing => _things.Values.OfType<T>();

    /// <summary>Every Thing with a label (case-insensitive), e.g. every device that takes a CR2032 battery.</summary>
    /// <param name="label">The label name; use the generated <c>Labels</c> constants.</param>
    public IEnumerable<Thing> WithLabel(string label) =>
        _things.Values.Where(t => t.Labels.Contains(label, StringComparer.OrdinalIgnoreCase));

    /// <summary>Gets a Thing by id.</summary>
    /// <param name="id">The source id.</param>
    /// <param name="thing">The Thing, when found.</param>
    public bool TryGet(string id, [NotNullWhen(true)] out Thing? thing) => _things.TryGetValue(id, out thing);

    internal void Add(Thing thing)
    {
        if (!_things.TryAdd(thing.Id, thing))
        {
            throw new InvalidOperationException($"A Thing with id '{thing.Id}' is already registered.");
        }
    }
}
