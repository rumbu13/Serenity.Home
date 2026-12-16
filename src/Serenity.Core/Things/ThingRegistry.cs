using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;

namespace Serenity.Things;

/// <summary>All Things of the model, by id. Things add themselves when created.</summary>
public sealed class ThingRegistry
{
    private readonly ConcurrentDictionary<string, Thing> _things = new(StringComparer.Ordinal);

    /// <summary>Every Thing.</summary>
    public IEnumerable<Thing> All => _things.Values;

    /// <summary>Every Thing of type <typeparamref name="T"/>, e.g. every <c>Light</c> from any area.</summary>
    /// <typeparam name="T">A generated Thing class.</typeparam>
    public IEnumerable<T> OfType<T>()
        where T : Thing => _things.Values.OfType<T>();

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
