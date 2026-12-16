namespace Serenity.Things;

/// <summary>A command call: which command on which Thing, with which arguments. Executing it comes with automation.</summary>
/// <param name="Thing">The Thing.</param>
/// <param name="Command">The command name.</param>
/// <param name="Arguments">The arguments, in parameter order; <see langword="null"/> for omitted optional ones.</param>
public readonly record struct CommandCall(Thing Thing, string Command, IReadOnlyList<object?> Arguments);
