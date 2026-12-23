using System.Text.Json.Serialization;

namespace Serenity.Description;

/// <summary>Everything one provider exposes: the content of <c>model/&lt;provider&gt;.json</c>.</summary>
public sealed record ProviderModel(string Provider, DateTimeOffset DiscoveredAt)
{
    /// <summary>Enumerations and records defined by this provider.</summary>
    public IReadOnlyList<NamedType> Types { get; init; } = [];

    public IReadOnlyList<ThingDescription> Things { get; init; } = [];
}

/// <summary>A Thing: anything in the house, from a floor to a container or an exchange rate.</summary>
/// <param name="Id">Unique and stable, prefixed by provider: <c>ha:light.office</c>.</param>
/// <param name="Name">Code-safe name fixed by the provider: <c>OfficeSwitch</c>.</param>
/// <param name="DisplayName">The source's own text: <c>Office Switch</c>.</param>
/// <param name="Kind">What it is: <c>area</c>, <c>light</c>, <c>lxc</c>. One kind has one shape within a provider.</param>
public sealed record ThingDescription(string Id, string Name, string DisplayName, string Kind)
{
    public ThingRole Role { get; init; }

    /// <summary>Hidden in the source.</summary>
    public bool Hidden { get; init; }

    public string? Description { get; init; }

    public IReadOnlyList<CapabilityUse> Capabilities { get; init; } = [];

    public IReadOnlyList<Relation> Relations { get; init; } = [];

    public IReadOnlyList<PropertyDescription> Properties { get; init; } = [];

    public IReadOnlyList<CommandDescription> Commands { get; init; } = [];

    public IReadOnlyList<EventDescription> Events { get; init; } = [];
}

public enum ThingRole
{
    /// <summary>A regular Thing.</summary>
    Normal,

    /// <summary>Diagnostics (signal strength, firmware); never absorbed into its parent.</summary>
    Diagnostic,

    /// <summary>A setting of its parent; never absorbed into its parent.</summary>
    Config,
}

/// <summary>A capability the Thing implements, with its static argument when the capability takes one.</summary>
public sealed record CapabilityUse(string Name)
{
    /// <summary>For <c>Measurement</c>: what is measured (<c>temperature</c>, <c>power</c>…).</summary>
    public string? Quantity { get; init; }

    /// <summary>For <c>Contact</c>, <c>Detection</c>, <c>Cover</c>: what it is for (<c>door</c>, <c>motion</c>…).</summary>
    public string? Purpose { get; init; }
}

public enum RelationType
{
    /// <summary>Is a component of: entity → device, node → cluster, task → the Thing it works on.</summary>
    PartOf,

    /// <summary>Is physically in: device → area, area → floor.</summary>
    LocatedIn,

    /// <summary>Runs on: container → node.</summary>
    HostedBy,

    /// <summary>Network uplink: client → switch or access point.</summary>
    ConnectedTo,

    /// <summary>Tagged with a label Thing.</summary>
    Label,
}

// The type is always written: PartOf is the enum's default and would otherwise be left out.
public sealed record Relation([property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] RelationType Type, string Target);

public sealed record PropertyDescription(string Name, TypeRef Type)
{
    /// <summary>Consumers may set it; the connector decides which source calls that takes.</summary>
    public bool Writable { get; init; }

    /// <summary>The capability this property belongs to, if any.</summary>
    public string? Capability { get; init; }

    public string? Description { get; init; }
}

/// <summary>A command parameter; a <see cref="TypeRef.NullableOf"/> parameter is optional.</summary>
public sealed record ParameterDescription(string Name, TypeRef Type)
{
    public string? Description { get; init; }
}

/// <summary>A real action (Restart, Snapshot). Changing a value is a property write, not a command.</summary>
public sealed record CommandDescription(string Name)
{
    public IReadOnlyList<ParameterDescription> Parameters { get; init; } = [];

    /// <summary>What the command returns, if anything; <c>Task</c> for commands that start long work.</summary>
    public TypeRef? Returns { get; init; }

    public string? Capability { get; init; }

    public string? Description { get; init; }
}

/// <summary>Something that happened (pressed, started). Not stored as state.</summary>
public sealed record EventDescription(string Name)
{
    public TypeRef? Payload { get; init; }

    public string? Capability { get; init; }

    public string? Description { get; init; }
}
