using System.Collections.Frozen;

namespace Serenity.Discovery;

/// <summary>Something that happens on a thing without lasting state, with an optional payload.</summary>
public sealed record EventInfo(string Name, ValueInfo? Payload = null)
{
    /// <summary>Raw source metadata.</summary>
    public IReadOnlyDictionary<string, string> Hints { get; init; } = FrozenDictionary<string, string>.Empty;
}
