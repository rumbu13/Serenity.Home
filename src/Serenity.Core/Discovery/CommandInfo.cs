using System.Collections.Frozen;

namespace Serenity.Discovery;

/// <summary>An operation that can be invoked on a thing.</summary>
public sealed record CommandInfo(string Name, params IReadOnlyList<NamedValue> Parameters)
{
    /// <summary>Raw source metadata (e.g. the source service name).</summary>
    public IReadOnlyDictionary<string, string> Hints { get; init; } = FrozenDictionary<string, string>.Empty;
}
