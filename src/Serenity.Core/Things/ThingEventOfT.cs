using Serenity.Runtime;

namespace Serenity.Things;

/// <summary>Something that happens on a Thing without lasting state, with a payload.</summary>
/// <typeparam name="T">The payload type.</typeparam>
public sealed class ThingEvent<T> : IEventTarget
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
    public event Action<T>? Raised;

    void IEventTarget.Notify(object? payload) => Raised?.Invoke(ValueConverter.To<T>(payload)!);
}
