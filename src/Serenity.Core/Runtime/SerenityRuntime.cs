using System.Threading.Channels;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Serenity.Automation;
using Serenity.Things;

namespace Serenity.Runtime;

/// <summary>
/// Runs the house: connectors report values into the state store, the store decides what changed, and one ordered
/// dispatcher hands changes and events to the Things (and so to automations). Commands go back to the connector that
/// owns the Thing, with retries.
/// </summary>
public sealed partial class SerenityRuntime : BackgroundService
{
    private static readonly TimeSpan[] s_retryDelays = [TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5)];
    private static readonly TimeSpan s_connectorRestartDelay = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan s_startupTimeout = TimeSpan.FromSeconds(30);

    private readonly Channel<IReadOnlyList<RuntimeEvent>> _queue = Channel.CreateUnbounded<IReadOnlyList<RuntimeEvent>>(
        new UnboundedChannelOptions { SingleReader = true });

    private readonly ThingRegistry _registry;
    private readonly IReadOnlyList<IConnector> _connectors;
    private readonly IReadOnlyList<IAutomation> _automations;
    private readonly INotifier _notifier;
    private readonly ILogger<SerenityRuntime> _logger;
    private List<(string Provider, ConnectorSink Sink)> _sinks = [];

    /// <summary>Creates the runtime.</summary>
    /// <param name="registry">Every Thing.</param>
    /// <param name="model">The generated model; created here so every Thing is registered.</param>
    /// <param name="connectors">The connectors of the configured providers.</param>
    /// <param name="automations">The automations to start.</param>
    /// <param name="notifier">Where command failures are reported.</param>
    /// <param name="timeProvider">The clock.</param>
    /// <param name="loggerFactory">Logging for the runtime and automations.</param>
    /// <param name="monitor">Records triggers and runs.</param>
    public SerenityRuntime(
        ThingRegistry registry,
        ModelHandle model,
        IEnumerable<IConnector> connectors,
        IEnumerable<IAutomation> automations,
        INotifier notifier,
        TimeProvider timeProvider,
        ILoggerFactory loggerFactory,
        AutomationMonitor monitor)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(loggerFactory);

        _registry = registry;
        _connectors = [.. connectors];
        _automations = [.. automations];
        _notifier = notifier;
        TimeProvider = timeProvider;
        LoggerFactory = loggerFactory;
        _logger = loggerFactory.CreateLogger<SerenityRuntime>();
        Monitor = monitor;
        registry.Runtime = this;
    }

    /// <summary>The current value of every property.</summary>
    public StateStore State => _registry.State;

    /// <summary>What automations do (triggers, runs).</summary>
    public AutomationMonitor Monitor { get; }

    /// <summary>The providers with a connector, and whether their first load is done.</summary>
    public IReadOnlyList<(string Provider, bool Ready)> Connectors => [.. _sinks.Select(s => (s.Provider, s.Sink.ReadyTask.IsCompleted))];

    /// <summary>Raised after each change or event was handed to its Thing (for the interface; keep handlers quick).</summary>
    public event Action<RuntimeEvent>? Dispatched;

    internal TimeProvider TimeProvider { get; }

    internal ILoggerFactory LoggerFactory { get; }

    internal CancellationToken Stopping { get; private set; }

    internal DateTimeOffset Now => TimeProvider.GetUtcNow();

    /// <summary>Executes a command on the connector that owns its Thing, retrying twice; notifies and throws when it still fails.</summary>
    /// <param name="call">The command call.</param>
    /// <param name="cancellationToken">Cancels the command.</param>
    public async Task ExecuteAsync(CommandCall call, CancellationToken cancellationToken)
    {
        IConnector connector = _connectors.FirstOrDefault(c => c.Owns(call.Thing.Id))
            ?? throw new InvalidOperationException($"No connector owns {call.Thing.Id}; is its provider configured?");

        object?[] arguments = [.. call.Arguments.Select(ValueConverter.ToNeutral)];
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                await connector.ExecuteAsync(call.Thing.Id, call.Command, arguments, cancellationToken).ConfigureAwait(false);
                LogCommand(_logger, call);
                return;
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                if (attempt > s_retryDelays.Length)
                {
                    LogCommandFailed(_logger, call, attempt, ex);
                    await _notifier.NotifyAsync("Command failed", $"{call}: {ex.Message}", CancellationToken.None).ConfigureAwait(false);
                    throw new CommandFailedException(call, attempt, ex);
                }

                LogCommandRetry(_logger, call, attempt, ex.Message);
                await Task.Delay(s_retryDelays[attempt - 1], TimeProvider, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        Stopping = stoppingToken;
        Task dispatcher = DispatchAsync(stoppingToken);
        List<(IConnector Connector, ConnectorSink Sink)> connectors = [.. _connectors.Select(c => (c, new ConnectorSink(this)))];
        _sinks = [.. connectors.Select(c => (c.Connector.Provider, c.Sink))];
        List<Task> running = [.. connectors.Select(c => RunConnectorAsync(c.Connector, c.Sink, stoppingToken))];

        await WaitForInitialLoadAsync(connectors, stoppingToken).ConfigureAwait(false);
        StartAutomations();

        await Task.WhenAll([dispatcher, .. running]).ConfigureAwait(false);
    }

    // Automations start once every connector has loaded its states (or the timeout passed, so one source being down
    // doesn't stop the house), and after the changes of that load have been dispatched: in Start, values are there.
    private async Task WaitForInitialLoadAsync(List<(IConnector Connector, ConnectorSink Sink)> connectors, CancellationToken stoppingToken)
    {
        Task all = Task.WhenAll(connectors.Select(c => c.Sink.ReadyTask));
        try
        {
            await all.WaitAsync(s_startupTimeout, TimeProvider, stoppingToken).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            LogStartupTimeout(_logger, s_startupTimeout, string.Join(", ", connectors.Where(c => !c.Sink.ReadyTask.IsCompleted).Select(c => c.Connector.Provider)));
        }

        TaskCompletionSource barrier = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Publish([new DispatchBarrier(barrier, Now)]);
        await barrier.Task.WaitAsync(stoppingToken).ConfigureAwait(false);
    }

    private void StartAutomations()
    {
        foreach (IAutomation automation in _automations)
        {
            string name = automation.GetType().Name;
            AutomationMonitor.Current = name;
            try
            {
                automation.Start();
                Monitor.AutomationStarted(name, null);
                LogAutomationStarted(_logger, name);
            }
            catch (Exception ex)
            {
                Monitor.AutomationStarted(name, ex);
                LogAutomationStartFailed(_logger, name, ex);
            }
            finally
            {
                AutomationMonitor.Current = null;
            }
        }
    }

    internal void Publish(IReadOnlyList<RuntimeEvent> events)
    {
        if (events.Count > 0)
        {
            _queue.Writer.TryWrite(events);
        }
    }

    private async Task DispatchAsync(CancellationToken stoppingToken)
    {
        try
        {
            await foreach (IReadOnlyList<RuntimeEvent> batch in _queue.Reader.ReadAllAsync(stoppingToken).ConfigureAwait(false))
            {
                foreach (RuntimeEvent runtimeEvent in batch)
                {
                    if (runtimeEvent is DispatchBarrier barrier)
                    {
                        barrier.Reached.TrySetResult();
                        continue;
                    }

                    if (!_registry.TryGet(runtimeEvent.ThingId, out Thing? thing))
                    {
                        continue; // not in the generated model (new since the last discovery)
                    }

                    try
                    {
                        thing.Dispatch(runtimeEvent);
                        Dispatched?.Invoke(runtimeEvent);
                    }
                    catch (Exception ex)
                    {
                        LogHandlerFailed(_logger, runtimeEvent.ThingId, ex);
                    }
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    private async Task RunConnectorAsync(IConnector connector, ConnectorSink sink, CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                LogConnectorStarting(_logger, connector.Provider);
                await connector.RunAsync(sink, stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                LogConnectorFailed(_logger, connector.Provider, s_connectorRestartDelay, ex);
            }

            sink.SetAllUnavailable();
            try
            {
                await Task.Delay(s_connectorRestartDelay, TimeProvider, stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Executed {Call}")]
    private static partial void LogCommand(ILogger logger, CommandCall call);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Call} failed (attempt {Attempt}), retrying: {Error}")]
    private static partial void LogCommandRetry(ILogger logger, CommandCall call, int attempt, string error);

    [LoggerMessage(Level = LogLevel.Error, Message = "{Call} failed after {Attempts} attempts")]
    private static partial void LogCommandFailed(ILogger logger, CommandCall call, int attempts, Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "Automation {Name} started")]
    private static partial void LogAutomationStarted(ILogger logger, string name);

    [LoggerMessage(Level = LogLevel.Error, Message = "Automation {Name} failed to start")]
    private static partial void LogAutomationStartFailed(ILogger logger, string name, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "A handler failed for {ThingId}")]
    private static partial void LogHandlerFailed(ILogger logger, string thingId, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Starting automations after {Timeout} without the initial states of: {Providers}")]
    private static partial void LogStartupTimeout(ILogger logger, TimeSpan timeout, string providers);

    [LoggerMessage(Level = LogLevel.Information, Message = "Connector {Provider} starting")]
    private static partial void LogConnectorStarting(ILogger logger, string provider);

    [LoggerMessage(Level = LogLevel.Error, Message = "Connector {Provider} failed; its Things are unavailable, restarting in {Delay}")]
    private static partial void LogConnectorFailed(ILogger logger, string provider, TimeSpan delay, Exception exception);
}
