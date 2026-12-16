namespace Serenity.Things;

/// <summary>Something that happens on a Thing without lasting state, without a payload.</summary>
/// <param name="name">The event name.</param>
public sealed class ThingEvent(string name)
{
    /// <summary>The event name.</summary>
    public string Name { get; } = name;

    /// <summary>Raised when the event happens.</summary>
    public event Action? Raised;

    internal void Raise() => Raised?.Invoke();
}
