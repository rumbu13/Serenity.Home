using Serenity.Runtime;

namespace Serenity.Things;

/// <summary>A read-only, observable value of a Thing, read from the runtime's state.</summary>
/// <typeparam name="T">The value type.</typeparam>
public sealed class ThingProperty<T> : IChangeTarget
{
    internal ThingProperty(Thing thing, string name)
    {
        Thing = thing;
        Name = name;
    }

    /// <summary>The Thing this property belongs to.</summary>
    public Thing Thing { get; }

    /// <summary>The property name, as the source calls it.</summary>
    public string Name { get; }

    /// <summary>The value; meaningful only when <see cref="Status"/> is <see cref="ValueStatus.Available"/>.</summary>
    public T? Value => Current is { Status: ValueStatus.Available } current ? ValueConverter.To<T>(current.Value) : default;

    /// <summary>Whether <see cref="Value"/> is known.</summary>
    public ValueStatus Status => Current.Status;

    /// <summary>When the value or status last changed; <see langword="null"/> before the first value.</summary>
    public DateTimeOffset? LastChanged => Thing.Registry.State.LastChanged(Thing.Id, Name);

    private ThingValue Current => Thing.Registry.State.Get(Thing.Id, Name);

    /// <summary>Raised after the value or status changed, including the first value after startup (old status <see cref="ValueStatus.Unknown"/>).</summary>
    public event Action<PropertyChange<T>>? Changed;

    /// <inheritdoc/>
    public override string ToString() => Status == ValueStatus.Available ? $"{Name} = {Value}" : $"{Name} ({Status})";

    void IChangeTarget.Notify(PropertyChanged change) =>
        Changed?.Invoke(new PropertyChange<T>(Typed(change.Old), change.Old.Status, Typed(change.New), change.New.Status, change.Timestamp));

    private static T? Typed(ThingValue value) => value.Status == ValueStatus.Available ? ValueConverter.To<T>(value.Value) : default;
}
