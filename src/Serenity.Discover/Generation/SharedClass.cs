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
