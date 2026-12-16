namespace Serenity.Discover.Generation;

/// <summary>A command parameter; optional parameters are nullable and default to <see langword="null"/>.</summary>
internal sealed record ParameterMember(string Name, string Type, bool Optional);
