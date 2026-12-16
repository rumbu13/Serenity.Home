namespace Serenity.Things;

/// <summary>Something that happens on a Thing without lasting state, without a payload.</summary>
public sealed class ThingEvent : IEventTarget
{
    internal ThingEvent(Thing thing, string name)
    {
        Thing = thing;
        Name = name;
    }

    /// <summary>The Thing this event belongs to.</summary>
    public Thing Thing { get; }

    /// <summary>The event name, as the source calls it.</summary>
    public string Name { get; }

    /// <summary>Raised when the event happens.</summary>
    public event Action? Raised;

    void IEventTarget.Notify(object? payload) => Raised?.Invoke();
}
