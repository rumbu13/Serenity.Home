using Microsoft.Extensions.Logging;
using Serenity.Runtime;

namespace Serenity.Automation;

/// <summary>Runs one trigger's actions with its run mode; failures are logged, never thrown into the dispatcher.</summary>
internal sealed partial class AutomationRun(string name, RunMode mode, SerenityRuntime runtime)
{
    private readonly Lock _lock = new();
    private readonly ILogger _logger = runtime.LoggerFactory.CreateLogger("Serenity.Automation");
    private CancellationTokenSource? _current;
    private int _running;

    public TimeProvider TimeProvider => runtime.TimeProvider;

    public void Start(Func<CancellationToken, Task> action)
    {
        CancellationTokenSource cts;
        lock (_lock)
        {
            if (mode == RunMode.Ignore && _running > 0)
            {
                LogSkipped(_logger, name);
                return;
            }

            if (mode == RunMode.Restart)
            {
                _current?.Cancel();
            }

            cts = CancellationTokenSource.CreateLinkedTokenSource(runtime.Stopping);
            if (mode != RunMode.Parallel)
            {
                _current = cts;
            }

            _running++;
        }

        _ = Task.Run(() => RunAsync(action, cts), CancellationToken.None);
    }

    /// <summary>Cancels the current run (a <c>for</c> condition stopped holding).</summary>
    public void Cancel()
    {
        lock (_lock)
        {
            _current?.Cancel();
        }
    }

    private async Task RunAsync(Func<CancellationToken, Task> action, CancellationTokenSource cts)
    {
        try
        {
            LogRunning(_logger, name);
            await action(cts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested)
        {
            LogCancelled(_logger, name);
        }
        catch (Exception ex)
        {
            LogFailed(_logger, name, ex);
        }
        finally
        {
            lock (_lock)
            {
                _running--;
                if (_current == cts)
                {
                    _current = null;
                }
            }

            cts.Dispose();
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "{Name}: running")]
    private static partial void LogRunning(ILogger logger, string name);

    [LoggerMessage(Level = LogLevel.Debug, Message = "{Name}: cancelled")]
    private static partial void LogCancelled(ILogger logger, string name);

    [LoggerMessage(Level = LogLevel.Debug, Message = "{Name}: skipped, still running")]
    private static partial void LogSkipped(ILogger logger, string name);

    [LoggerMessage(Level = LogLevel.Error, Message = "{Name}: failed")]
    private static partial void LogFailed(ILogger logger, string name, Exception exception);
}
