using System.Text.Json;
using Serenity.Things;

namespace Serenity.Runtime;

/// <summary>
/// A property value as a provider reports it, with its status. Values are in neutral form: the declared primitive type
/// (<see cref="bool"/>, <see cref="double"/>, <see cref="DateTimeOffset"/>...), the source string for an enumeration,
/// and a <see cref="JsonElement"/> for records, lists and maps. Generated properties convert them to their C# type.
/// </summary>
/// <param name="Value">The value; meaningful only when <paramref name="Status"/> is <see cref="ValueStatus.Available"/>.</param>
/// <param name="Status">Whether the value is known.</param>
public readonly record struct ThingValue(object? Value, ValueStatus Status)
{
    /// <summary>The source has no value right now (HA <c>unknown</c>).</summary>
    public static ThingValue Unknown { get; } = new(null, ValueStatus.Unknown);

    /// <summary>The source can't reach the Thing (HA <c>unavailable</c>, a node offline).</summary>
    public static ThingValue Unavailable { get; } = new(null, ValueStatus.Unavailable);

    /// <summary>An available value.</summary>
    /// <param name="value">The value in neutral form; <see langword="null"/> for a legitimately absent value.</param>
    public static ThingValue Of(object? value) => new(value, ValueStatus.Available);

    /// <summary>Whether two values are the same, comparing JSON values by content.</summary>
    /// <param name="other">The other value.</param>
    public bool SameAs(ThingValue other) =>
        Status == other.Status
        && (Value, other.Value) switch
        {
            (null, null) => true,
            (JsonElement a, JsonElement b) => JsonElement.DeepEquals(a, b),
            ({ } a, { } b) => a.Equals(b),
            _ => false,
        };

    /// <inheritdoc/>
    public override string ToString() => Status == ValueStatus.Available ? Value?.ToString() ?? "null" : Status.ToString();
}
