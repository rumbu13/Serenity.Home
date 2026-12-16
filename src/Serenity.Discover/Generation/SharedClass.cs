namespace Serenity.Discover.Generation;

/// <summary>
/// The generated class shared by every Thing of one (provider, kind), e.g. <c>Light</c> for all HA lights. Its members are
/// the union of what those Things report.
/// </summary>
internal sealed class SharedClass(string provider, string kind, string name, string fullName)
{
    public string Provider { get; } = provider;

    public string Kind { get; } = kind;

    /// <summary>The C# class name, e.g. <c>SensorTemperature</c>.</summary>
    public string Name { get; } = name;

    /// <summary>The fully qualified name, with <c>global::</c>.</summary>
    public string FullName { get; } = fullName;

    public List<PropertyMember> Properties { get; } = [];

    public List<CommandMember> Commands { get; } = [];

    public List<EventMember> Events { get; } = [];

    public List<RelationMember> Relations { get; } = [];

    /// <summary>Every member name, including the inherited <c>Thing</c> members, for collision checks.</summary>
    public HashSet<string> MemberNames { get; } = new(StringComparer.Ordinal);

    /// <summary>How many Things use this class.</summary>
    public int ThingCount { get; set; }
}

/// <summary>A property: C# name, source name, C# value type and an optional doc line (unit, range).</summary>
internal sealed record PropertyMember(string Name, string SourceName, string Type, string? Doc);

/// <summary>A command: C# name, source name and parameters.</summary>
internal sealed record CommandMember(string Name, string SourceName, IReadOnlyList<ParameterMember> Parameters);

/// <summary>A command parameter; optional parameters are nullable and default to <see langword="null"/>.</summary>
internal sealed record ParameterMember(string Name, string Type, bool Optional);

/// <summary>An event: C# name, source name and payload type (<see langword="null"/> for none).</summary>
internal sealed record EventMember(string Name, string SourceName, string? PayloadType);

/// <summary>A navigable relation (e.g. <c>Labels</c>): C# name and source relation name.</summary>
internal sealed record RelationMember(string Name, string SourceName);
