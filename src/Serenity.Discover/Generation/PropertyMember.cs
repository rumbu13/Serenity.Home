namespace Serenity.Discover.Generation;

/// <summary>A property: C# name, source name, C# value type and an optional doc line (unit, range).</summary>
internal sealed record PropertyMember(string Name, string SourceName, string Type, string? Doc);
