using Microsoft.Extensions.Logging;
using Serenity.Discovery;

namespace Serenity.Runtime;

/// <summary>
/// Base for connectors that poll: runs discovery once to learn the Things (the same shape as the generated code), then
/// polls every <see cref="Interval"/>. A failed poll marks the connector's Things unavailable; the next good one brings
/// them back.
/// </summary>
/// <param name="provider">The provider's discovery, run once at start.</param>
/// <param name="logger">Logging.</param>
public abstract partial class PollingConnector(IProvider provider, ILogger logger) : IConnector
{
    private Dictionary<string, ThingInfo> _things = [];

    /// <inheritdoc/>
    public string Provider => provider.Name;

    /// <summary>The prefix of this provider's Thing ids, e.g. <c>pve:</c>.</summary>
    protected abstract string IdPrefix { get; }

    /// <summary>How often to poll.</summary>
    protected abstract TimeSpan Interval { get; }

    /// <summary>The Things discovery found, by id.</summary>
    protected IReadOnlyDictionary<string, ThingInfo> Things => _things;

    /// <inheritdoc/>
    public bool Owns(string thingId) => thingId.StartsWith(IdPrefix, StringComparison.Ordinal);

    /// <inheritdoc/>
    public async Task RunAsync(IThingSink sink, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(sink);

        IReadOnlyList<ThingInfo> discovered = await provider.DiscoverAsync(cancellationToken).ConfigureAwait(false);
        _things = discovered.ToDictionary(t => t.Id, StringComparer.Ordinal);
        LogDiscovered(logger, Provider, _things.Count);

        bool failing = false;
        while (true)
        {
            try
            {
                await PollAsync(sink, cancellationToken).ConfigureAwait(false);
                sink.Ready();
                if (failing)
                {
                    LogRecovered(logger, Provider);
                    failing = false;
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                if (!failing)
                {
                    LogPollFailed(logger, Provider, ex.Message);
                    failing = true;
                }

                sink.SetAllUnavailable();
            }

            await Task.Delay(Interval, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <inheritdoc/>
    public abstract Task ExecuteAsync(string thingId, string command, IReadOnlyList<object?> arguments, CancellationToken cancellationToken);

    /// <summary>Reads the source once and reports what it sees.</summary>
    /// <param name="sink">Where to report.</param>
    /// <param name="cancellationToken">Stops the poll.</param>
    protected abstract Task PollAsync(IThingSink sink, CancellationToken cancellationToken);

    /// <summary>Reports every property of a Thing as unavailable (the source says it can't reach it).</summary>
    /// <param name="sink">Where to report.</param>
    /// <param name="thingId">The Thing.</param>
    protected void ReportUnavailable(IThingSink sink, string thingId)
    {
        ArgumentNullException.ThrowIfNull(sink);
        if (_things.TryGetValue(thingId, out ThingInfo? info))
        {
            sink.Report(thingId, info.Properties.Select(p => KeyValuePair.Create(p.Name, ThingValue.Unavailable)));
        }
    }

    /// <summary>The argument at <paramref name="index"/>, or <see langword="null"/>.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <param name="index">The parameter position.</param>
    protected static object? Argument(IReadOnlyList<object?> arguments, int index) =>
        arguments is not null && index < arguments.Count ? arguments[index] : null;

    [LoggerMessage(Level = LogLevel.Information, Message = "{Provider}: {Count} Things discovered")]
    private static partial void LogDiscovered(ILogger logger, string provider, int count);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Provider}: poll failed, its Things are unavailable until it works again: {Error}")]
    private static partial void LogPollFailed(ILogger logger, string provider, string error);

    [LoggerMessage(Level = LogLevel.Information, Message = "{Provider}: polling works again")]
    private static partial void LogRecovered(ILogger logger, string provider);
}
