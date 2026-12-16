namespace Serenity.Runtime;

/// <summary>
/// Where a connector reports what it sees. Connectors only report current values; the runtime keeps the state and
/// decides what actually changed.
/// </summary>
public interface IThingSink
{
    /// <summary>Reports values of one Thing. They are applied together before any change is raised.</summary>
    /// <param name="thingId">The Thing's id.</param>
    /// <param name="values">Property values by property name (the source name, as in discovery).</param>
    void Report(string thingId, IEnumerable<KeyValuePair<string, ThingValue>> values);

    /// <summary>Marks every known property of a Thing unavailable (the source can't reach it).</summary>
    /// <param name="thingId">The Thing's id.</param>
    void SetUnavailable(string thingId);

    /// <summary>Marks every Thing this connector reported unavailable (the connection to the source is lost).</summary>
    void SetAllUnavailable();

    /// <summary>Raises an event (button pressed, movie played). Events are passed through, never compared.</summary>
    /// <param name="thingId">The Thing's id.</param>
    /// <param name="eventName">The event name, as in discovery.</param>
    /// <param name="payload">The payload in neutral form (see <see cref="ThingValue"/>); <see langword="null"/> for none.</param>
    void Raise(string thingId, string eventName, object? payload = null);

    /// <summary>
    /// Says the first full load is done (all states read once). Automations start when every connector is ready, or
    /// after the runtime's startup timeout. Calling it again does nothing.
    /// </summary>
    void Ready();
}
