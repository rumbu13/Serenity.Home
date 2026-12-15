using System.Collections.Frozen;

namespace Serenity.Discovery;

/// <summary>A discovered thing, as reported by a provider. Interpretation is the generator's job.</summary>
/// <param name="Id">Stable source identifier, e.g. <c>ha:light.kitchen</c> or <c>pve:lxc/105</c>.</param>
/// <param name="Name">Display name from the source.</param>
/// <param name="Kind">Free-text kind from the source, e.g. <c>area</c>, <c>light</c>, <c>lxc</c>.</param>
public sealed record ThingInfo(string Id, string Name, string Kind)
{
    /// <summary>Raw source metadata (manufacturer, model, mac, ...).</summary>
    public IReadOnlyDictionary<string, string> Hints { get; init; } = FrozenDictionary<string, string>.Empty;

    public IReadOnlyList<RelationInfo> Relations { get; init; } = [];

    public IReadOnlyList<PropertyInfo> Properties { get; init; } = [];

    public IReadOnlyList<CommandInfo> Commands { get; init; } = [];

    public IReadOnlyList<EventInfo> Events { get; init; } = [];
}
