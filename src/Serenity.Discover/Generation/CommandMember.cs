namespace Serenity.Discover.Generation;

/// <summary>A command: C# name, source name and parameters.</summary>
internal sealed record CommandMember(string Name, string AsyncName, string SourceName, IReadOnlyList<ParameterMember> Parameters);
