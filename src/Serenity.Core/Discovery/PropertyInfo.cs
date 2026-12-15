using System.Collections.Frozen;

namespace Serenity.Discovery;

/// <summary>A read-only, observable value of a thing. Changes happen through commands.</summary>
public sealed record PropertyInfo(string Name, ValueInfo Type)
{
    /// <summary>Raw source metadata (device_class, state_class, ...).</summary>
    public IReadOnlyDictionary<string, string> Hints { get; init; } = FrozenDictionary<string, string>.Empty;
}
