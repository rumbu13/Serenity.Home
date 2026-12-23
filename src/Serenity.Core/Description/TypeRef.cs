namespace Serenity.Description;

// The kinds are named like the JSON spells them (int, string), on purpose.
#pragma warning disable CA1720 // Identifier contains type name

/// <summary>The primitive kinds a value can have.</summary>
public enum PrimitiveKind
{
    Bool,
    Int,
    Long,
    Double,
    Decimal,
    String,
    Guid,
    DateTime,
    Date,
    Time,
    Duration,
    Uri,
}

/// <summary>
/// The type of a value: a property, a parameter, a command result or an event payload. Enumerations and records are
/// defined once (<see cref="NamedType"/>) and referenced by name.
/// </summary>
public abstract record TypeRef
{
    private TypeRef()
    {
    }

    public static Primitive Bool { get; } = new(PrimitiveKind.Bool);

    public static Primitive Int { get; } = new(PrimitiveKind.Int);

    public static Primitive Long { get; } = new(PrimitiveKind.Long);

    public static Primitive Double { get; } = new(PrimitiveKind.Double);

    public static Primitive Decimal { get; } = new(PrimitiveKind.Decimal);

    public static Primitive String { get; } = new(PrimitiveKind.String);

    public static Primitive DateTime { get; } = new(PrimitiveKind.DateTime);

    public static Primitive Date { get; } = new(PrimitiveKind.Date);

    public static Primitive Duration { get; } = new(PrimitiveKind.Duration);

    /// <summary>An <see cref="PrimitiveKind.Int"/> percentage, 0 to 100.</summary>
    public static Primitive Percent { get; } = new(PrimitiveKind.Int) { Unit = "%", Min = 0, Max = 100 };

    /// <summary>A reference to a named type.</summary>
    public static Ref Of(string name) => new(name);

    /// <summary>A plain value. Numbers may carry a unit and a range.</summary>
    public sealed record Primitive(PrimitiveKind Kind) : TypeRef
    {
        public string? Unit { get; init; }

        public double? Min { get; init; }

        public double? Max { get; init; }

        public double? Step { get; init; }

        public bool IsNumeric => Kind is PrimitiveKind.Int or PrimitiveKind.Long or PrimitiveKind.Double or PrimitiveKind.Decimal;
    }

    /// <summary>A named enumeration or record, defined by the provider or by the capability catalog.</summary>
    public sealed record Ref(string Name) : TypeRef;

    public sealed record ListOf(TypeRef Item) : TypeRef;

    /// <summary>A map; the key is a string or an enumeration.</summary>
    public sealed record MapOf(TypeRef Key, TypeRef Value) : TypeRef;

    /// <summary>
    /// The value may legitimately be empty. On a command parameter it also means the parameter is optional.
    /// </summary>
    public sealed record NullableOf(TypeRef Inner) : TypeRef;

    /// <summary>The type without <see cref="NullableOf"/>.</summary>
    public TypeRef NonNullable => this is NullableOf nullable ? nullable.Inner.NonNullable : this;
}

/// <summary>An enumeration or a record, defined once and referenced by <see cref="TypeRef.Ref"/>.</summary>
public abstract record NamedType(string Name);

/// <summary>A fixed set of values, as the source spells them.</summary>
public sealed record EnumType(string Name, IReadOnlyList<string> Values) : NamedType(Name);

/// <summary>A composite value. A record may not contain itself, directly or indirectly.</summary>
public sealed record RecordType(string Name, IReadOnlyList<Member> Members) : NamedType(Name);

/// <summary>A member of a record.</summary>
public sealed record Member(string Name, TypeRef Type);
