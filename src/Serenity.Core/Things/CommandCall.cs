using System.Runtime.CompilerServices;

namespace Serenity.Things;

/// <summary>
/// A command call: which command on which Thing, with which arguments. Nothing runs until it is awaited or executed,
/// so a call can be passed around as an action (<c>motion.State.WhenOn(light.TurnOn())</c>).
/// </summary>
/// <param name="Thing">The Thing.</param>
/// <param name="Command">The command name.</param>
/// <param name="Arguments">The arguments, in parameter order; <see langword="null"/> for omitted optional ones.</param>
public readonly record struct CommandCall(Thing Thing, string Command, IReadOnlyList<object?> Arguments)
{
    /// <summary>Executes the command through the runtime, with retries; throws when it still fails.</summary>
    /// <param name="cancellationToken">Cancels the command.</param>
    public Task ExecuteAsync(CancellationToken cancellationToken = default) => Thing.ExecuteAsync(this, cancellationToken);

    /// <summary>Makes <c>await light.TurnOff()</c> work.</summary>
    public TaskAwaiter GetAwaiter() => ExecuteAsync().GetAwaiter();

    /// <inheritdoc/>
    public override string ToString() => $"{Thing.Name}.{Command}({string.Join(", ", Arguments)})";
}
