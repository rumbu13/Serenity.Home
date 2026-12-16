namespace Serenity.Things;

/// <summary>A read-only, observable value of a Thing.</summary>
/// <typeparam name="T">The value type.</typeparam>
/// <param name="name">The property name.</param>
public sealed class ThingProperty<T>(string name)
{
    /// <summary>The property name.</summary>
    public string Name { get; } = name;

    /// <summary>The value; meaningful only when <see cref="Status"/> is <see cref="ValueStatus.Available"/>.</summary>
    public T? Value { get; private set; }

    /// <summary>Whether <see cref="Value"/> is known.</summary>
    public ValueStatus Status { get; private set; } = ValueStatus.Unknown;

    /// <summary>When the value or status last changed.</summary>
    public DateTimeOffset LastChanged { get; private set; }

    /// <summary>Raised after the value or status changed.</summary>
    public event Action<PropertyChange<T>>? Changed;

    /// <inheritdoc/>
    public override string ToString() => Status == ValueStatus.Available ? $"{Name} = {Value}" : $"{Name} ({Status})";

    internal void Set(T? value, ValueStatus status, DateTimeOffset timestamp)
    {
        if (status == Status && EqualityComparer<T?>.Default.Equals(value, Value))
        {
            return;
        }

        PropertyChange<T> change = new(Value, Status, value, status);
        (Value, Status, LastChanged) = (value, status, timestamp);
        Changed?.Invoke(change);
    }
}
