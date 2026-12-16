namespace Serenity.Discover.Generation;

/// <summary>An event: C# name, source name and payload type (<see langword="null"/> for none).</summary>
internal sealed record EventMember(string Name, string SourceName, string? PayloadType);
