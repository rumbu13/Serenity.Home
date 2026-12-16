namespace Serenity.Discover.Generation;

/// <summary>A navigable relation (e.g. <c>Labels</c>): C# name and source relation name.</summary>
internal sealed record RelationMember(string Name, string SourceName);
