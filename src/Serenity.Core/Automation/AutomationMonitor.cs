using System.Collections.Concurrent;

namespace Serenity.Automation;

/// <summary>How a trigger's run ended.</summary>
public enum RunOutcome
{
    /// <summary>Still running.</summary>
    Running,

    /// <summary>Finished without errors.</summary>
    Succeeded,

    /// <summary>Cancelled (restarted, a <c>for</c> condition broke, or the Host stopped).</summary>
    Cancelled,

    /// <summary>Threw.</summary>
    Failed,

    /// <summary>Not started: still running in <see cref="RunMode.Ignore"/>.</summary>
    Skipped,
}

/// <summary>One run of a trigger.</summary>
/// <param name="Automation">The automation class.</param>
/// <param name="Trigger">The trigger, e.g. <c>Hallway Motion State when</c>.</param>
/// <param name="Started">When it started.</param>
/// <param name="Duration">How long it took, once finished.</param>
/// <param name="Outcome">How it ended.</param>
/// <param name="Error">The error message, when it failed.</param>
public sealed record AutomationRunRecord(string Automation, string Trigger, DateTimeOffset Started, TimeSpan? Duration, RunOutcome Outcome, string? Error);

/// <summary>A trigger set up by an automation, with its counters.</summary>
public sealed class TriggerInfo
{
    internal TriggerInfo(string automation, string name, RunMode mode) => (Automation, Name, Mode) = (automation, name, mode);

    /// <summary>The automation class that set it up.</summary>
    public string Automation { get; }

    /// <summary>The trigger, e.g. <c>Hallway Motion State when</c>.</summary>
    public string Name { get; }

    /// <summary>The run mode.</summary>
    public RunMode Mode { get; }

    /// <summary>How many runs started.</summary>
    public int Runs { get; internal set; }

    /// <summary>How many runs failed.</summary>
    public int Failures { get; internal set; }

    /// <summary>How many runs are going now.</summary>
    public int Running { get; internal set; }

    /// <summary>The last run, if any.</summary>
    public AutomationRunRecord? Last { get; internal set; }
}

/// <summary>An automation class and whether it started.</summary>
/// <param name="Name">The class name.</param>
/// <param name="Started">Whether <c>Start</c> succeeded.</param>
/// <param name="Error">The error from <c>Start</c>, if it failed.</param>
public sealed record AutomationInfo(string Name, bool Started, string? Error);

/// <summary>What automations do: their triggers, counters and recent runs, in memory, for the interface.</summary>
public sealed class AutomationMonitor
{
    private const int RecentCapacity = 200;
    private static readonly AsyncLocal<string?> s_current = new();

    private readonly ConcurrentQueue<AutomationRunRecord> _recent = new();
    private readonly ConcurrentDictionary<string, AutomationInfo> _automations = new(StringComparer.Ordinal);
    private readonly List<TriggerInfo> _triggers = [];
    private readonly Lock _lock = new();

    /// <summary>Raised after anything changed (a run started or ended, an automation started).</summary>
    public event Action? Changed;

    /// <summary>The automation classes.</summary>
    public IReadOnlyList<AutomationInfo> Automations => [.. _automations.Values.OrderBy(a => a.Name, StringComparer.Ordinal)];

    /// <summary>Every trigger.</summary>
    public IReadOnlyList<TriggerInfo> Triggers
    {
        get
        {
            lock (_lock)
            {
                return [.. _triggers];
            }
        }
    }

    /// <summary>The most recent runs, newest first.</summary>
    public IReadOnlyList<AutomationRunRecord> Recent => [.. _recent.Reverse()];

    /// <summary>The automation whose <c>Start</c> is running (triggers set up now belong to it).</summary>
    internal static string? Current
    {
        get => s_current.Value;
        set => s_current.Value = value;
    }

    internal void AutomationStarted(string name, Exception? error)
    {
        _automations[name] = new AutomationInfo(name, error is null, error?.Message);
        Changed?.Invoke();
    }

    internal TriggerInfo AddTrigger(string name, RunMode mode)
    {
        TriggerInfo trigger = new(Current ?? "(outside an automation)", name, mode);
        lock (_lock)
        {
            _triggers.Add(trigger);
        }

        return trigger;
    }

    internal void Record(TriggerInfo trigger, AutomationRunRecord run)
    {
        lock (_lock)
        {
            switch (run.Outcome)
            {
                case RunOutcome.Running:
                    trigger.Runs++;
                    trigger.Running++;
                    break;
                case RunOutcome.Skipped:
                    break;
                default:
                    trigger.Running = Math.Max(0, trigger.Running - 1);
                    trigger.Failures += run.Outcome == RunOutcome.Failed ? 1 : 0;
                    break;
            }

            trigger.Last = run;
        }

        if (run.Outcome != RunOutcome.Running)
        {
            _recent.Enqueue(run);
            while (_recent.Count > RecentCapacity && _recent.TryDequeue(out _))
            {
            }
        }

        Changed?.Invoke();
    }
}
