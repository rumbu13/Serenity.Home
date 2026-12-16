namespace Serenity.Runtime;

/// <summary>
/// The current value and status of every property, in memory only (rebuilt from the sources at startup).
/// Applying values returns what actually changed.
/// </summary>
public sealed class StateStore
{
    private readonly Lock _lock = new();
    private readonly Dictionary<string, Dictionary<string, Entry>> _things = new(StringComparer.Ordinal);

    /// <summary>A property's current value; <see cref="ThingValue.Unknown"/> until a provider reports one.</summary>
    /// <param name="thingId">The Thing's id.</param>
    /// <param name="property">The property name.</param>
    public ThingValue Get(string thingId, string property) => Find(thingId, property).Value;

    /// <summary>When a property's value or status last changed; <see langword="null"/> before the first value.</summary>
    /// <param name="thingId">The Thing's id.</param>
    /// <param name="property">The property name.</param>
    public DateTimeOffset? LastChanged(string thingId, string property) => Find(thingId, property).Changed;

    /// <summary>Applies values to one Thing and returns the changes, in the order given.</summary>
    /// <param name="thingId">The Thing's id.</param>
    /// <param name="values">Values by property name.</param>
    /// <param name="timestamp">The time of the changes.</param>
    public List<PropertyChanged> Apply(string thingId, IEnumerable<KeyValuePair<string, ThingValue>> values, DateTimeOffset timestamp)
    {
        List<PropertyChanged> changes = [];
        lock (_lock)
        {
            Dictionary<string, Entry> properties = Properties(thingId);
            foreach ((string property, ThingValue value) in values)
            {
                ThingValue old = properties.TryGetValue(property, out Entry entry) ? entry.Value : ThingValue.Unknown;
                if (!old.SameAs(value))
                {
                    properties[property] = new Entry(value, timestamp);
                    changes.Add(new PropertyChanged(thingId, property, old, value, timestamp));
                }
            }
        }

        return changes;
    }

    /// <summary>Marks every known property of a Thing unavailable and returns the changes.</summary>
    /// <param name="thingId">The Thing's id.</param>
    /// <param name="timestamp">The time of the changes.</param>
    public List<PropertyChanged> MarkUnavailable(string thingId, DateTimeOffset timestamp)
    {
        lock (_lock)
        {
            return _things.TryGetValue(thingId, out Dictionary<string, Entry>? properties)
                ? Apply(thingId, [.. properties.Keys.Select(p => KeyValuePair.Create(p, ThingValue.Unavailable))], timestamp)
                : [];
        }
    }

    private Dictionary<string, Entry> Properties(string thingId)
    {
        if (!_things.TryGetValue(thingId, out Dictionary<string, Entry>? properties))
        {
            properties = new(StringComparer.Ordinal);
            _things[thingId] = properties;
        }

        return properties;
    }

    private (ThingValue Value, DateTimeOffset? Changed) Find(string thingId, string property)
    {
        lock (_lock)
        {
            return _things.TryGetValue(thingId, out Dictionary<string, Entry>? properties) && properties.TryGetValue(property, out Entry entry)
                ? (entry.Value, entry.Changed)
                : (ThingValue.Unknown, null);
        }
    }

    private readonly record struct Entry(ThingValue Value, DateTimeOffset Changed);
}
