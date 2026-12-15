using System.Collections.Frozen;

namespace Serenity.Discovery;

/// <summary>
/// The type of a value. Records nest to any depth through <see cref="NamedValue"/>, but a record
/// may not contain itself, directly or indirectly; the generator rejects cycles.
/// </summary>
public abstract record ValueInfo
{
    private static readonly FrozenSet<Type> s_primitives = new[]
    {
        typeof(bool), typeof(byte), typeof(sbyte), typeof(short), typeof(ushort), typeof(int), typeof(uint),
        typeof(long), typeof(ulong), typeof(float), typeof(double), typeof(decimal), typeof(char), typeof(string),
        typeof(Guid), typeof(DateTime), typeof(DateTimeOffset), typeof(DateOnly), typeof(TimeOnly), typeof(TimeSpan),
        typeof(Uri),
    }.ToFrozenSet();

    private static readonly FrozenSet<Type> s_numerics = new[]
    {
        typeof(byte), typeof(sbyte), typeof(short), typeof(ushort), typeof(int), typeof(uint),
        typeof(long), typeof(ulong), typeof(float), typeof(double), typeof(decimal),
    }.ToFrozenSet();

    private ValueInfo()
    {
    }

    /// <summary>Creates a <see cref="Primitive"/> for <typeparamref name="T"/>.</summary>
    public static Primitive Of<T>() => new(typeof(T));

    /// <summary>A regular C# type. Numeric types may carry a unit and a range.</summary>
    public sealed record Primitive : ValueInfo
    {
        public Primitive(Type type)
        {
            ArgumentNullException.ThrowIfNull(type);
            if (!s_primitives.Contains(type))
            {
                throw new ArgumentException($"'{type}' is not a supported primitive type.", nameof(type));
            }

            Type = type;
        }

        public Type Type { get; }

        public bool IsNumeric => s_numerics.Contains(Type);

        public string? Unit { get; init; }

        public double? Min { get; init; }

        public double? Max { get; init; }

        public double? Step { get; init; }
    }

    /// <summary>A named set of string values.</summary>
    public sealed record Enumeration(string Name, IReadOnlyList<string> Values) : ValueInfo;

    /// <summary>A named composite of members; members may be records themselves.</summary>
    public sealed record Record(string Name, IReadOnlyList<NamedValue> Members) : ValueInfo;

    /// <summary>A list of <paramref name="Item"/> values.</summary>
    public sealed record List(ValueInfo Item) : ValueInfo;

    /// <summary>A dictionary from <paramref name="Key"/> to <paramref name="Value"/>.</summary>
    public sealed record Map(ValueInfo Key, ValueInfo Value) : ValueInfo;

    /// <summary>A value that may be absent.</summary>
    public sealed record Nullable(ValueInfo Inner) : ValueInfo;
}
