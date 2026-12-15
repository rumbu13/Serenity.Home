namespace Serenity.Discovery;

/// <summary>A named, typed value: a command parameter or a record member.</summary>
public sealed record NamedValue(string Name, ValueInfo Type);
