namespace Serenity.Things;

/// <summary>Something that happens on a Thing without lasting state, with a payload.</summary>
/// <typeparam name="T">The payload type.</typeparam>
/// <param name="name">The event name.</param>
public sealed class ThingEvent<T>(string name)
{
    /// <summary>The event name.</summary>
    public string Name { get; } = name;

    /// <summary>Raised when the event happens.</summary>
    public event Action<T>? Raised;

    internal void Raise(T payload) => Raised?.Invoke(payload);
}
