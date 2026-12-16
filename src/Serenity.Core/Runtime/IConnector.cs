namespace Serenity.Runtime;

/// <summary>
/// The runtime side of a provider: keeps the values of its Things current and executes their commands.
/// Discovery (<see cref="Discovery.IProvider"/>) and runtime live in the same provider project.
/// </summary>
public interface IConnector
{
    /// <summary>The provider name, as in discovery (e.g. <c>HomeAssistant</c>).</summary>
    string Provider { get; }

    /// <summary>Whether a Thing belongs to this connector (usually by id prefix, e.g. <c>ha:</c>).</summary>
    /// <param name="thingId">The Thing's id.</param>
    bool Owns(string thingId);

    /// <summary>
    /// Reports values into <paramref name="sink"/> until cancelled, by push or polling. Reconnecting is the
    /// connector's job; if this throws, the runtime marks its Things unavailable and runs it again after a delay.
    /// </summary>
    /// <param name="sink">Where to report values and events.</param>
    /// <param name="cancellationToken">Stops the connector.</param>
    Task RunAsync(IThingSink sink, CancellationToken cancellationToken);

    /// <summary>Executes a command. Throws when it fails; the runtime retries.</summary>
    /// <param name="thingId">The Thing's id.</param>
    /// <param name="command">The command name, as in discovery.</param>
    /// <param name="arguments">The arguments in parameter order, in neutral form (see <see cref="ThingValue"/>); <see langword="null"/> for omitted ones.</param>
    /// <param name="cancellationToken">Cancels the command.</param>
    Task ExecuteAsync(string thingId, string command, IReadOnlyList<object?> arguments, CancellationToken cancellationToken);
}
