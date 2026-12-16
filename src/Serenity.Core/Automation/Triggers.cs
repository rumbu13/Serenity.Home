using Serenity.Runtime;
using Serenity.Things;

namespace Serenity.Automation;

/// <summary>
/// Triggers for automations: <c>motion.State.WhenOn(light.TurnOn())</c>,
/// <c>motion.State.WhenOff(light.TurnOff(), @for: TimeSpan.FromMinutes(2))</c>, <c>emby.PlaybackStarted.When(...)</c>.
/// Automations start after the initial load. Conditions (<c>WhenOn</c>, <c>When</c>...) start from the value at
/// subscription and fire on transitions only: not on a first value, and not on a value coming back unchanged after a
/// gap (unknown or unavailable, e.g. a dropped connection). <c>WhenChanged</c> sees every change, first values included.
/// Triggers live as long as the runtime.
/// </summary>
public static class Triggers
{
    /// <summary>Runs <paramref name="action"/> on every change of value or status, including a first value (old status Unknown).</summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="property">The property.</param>
    /// <param name="action">What to do, with the change and a token cancelled per <paramref name="mode"/>.</param>
    /// <param name="mode">What happens when it fires again while running.</param>
    public static void WhenChanged<T>(this ThingProperty<T> property, Func<PropertyChange<T>, CancellationToken, Task> action, RunMode mode = RunMode.Restart)
    {
        ArgumentNullException.ThrowIfNull(property);
        AutomationRun run = Run(property, "changed", mode);
        void Handler(PropertyChange<T> change) => run.Start(ct => action(change, ct));

        property.Changed += Handler;
    }

    /// <summary>
    /// Runs <paramref name="action"/> when <paramref name="condition"/> becomes true. With <paramref name="for"/>, only
    /// if it stays true that long (any change that makes it false cancels the wait, and a running action).
    /// </summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="property">The property.</param>
    /// <param name="condition">The condition on the value (only checked when the value is available).</param>
    /// <param name="action">What to do.</param>
    /// <param name="for">How long the condition must hold first.</param>
    /// <param name="mode">What happens when it fires again while running.</param>
    public static void When<T>(this ThingProperty<T> property, Func<T?, bool> condition, Func<CancellationToken, Task> action, TimeSpan? @for = null, RunMode mode = RunMode.Restart)
    {
        ArgumentNullException.ThrowIfNull(property);
        ArgumentNullException.ThrowIfNull(condition);
        AutomationRun run = Run(property, "when", mode);
        // The condition on the last available value; null until there is one. Seeded now: automations start after the
        // initial load, so the value at subscription is the starting point, not a change.
        bool? held = property.Status == ValueStatus.Available ? condition(property.Value) : null;
        void Handler(PropertyChange<T> change)
        {
            // Unknown or unavailable is a gap, not a change: coming back with the same value doesn't trigger.
            if (change.NewStatus != ValueStatus.Available)
            {
                if (@for is not null && held == true)
                {
                    run.Cancel();
                }

                return;
            }

            bool now = condition(change.NewValue);
            bool? before = held;
            held = now;
            if (before is null)
            {
                return; // the first value of a source that loaded late: a starting point, not a transition
            }

            if (now && before == false)
            {
                run.Start(@for is { } delay
                    ? async ct =>
                    {
                        await Task.Delay(delay, run.TimeProvider, ct).ConfigureAwait(false);
                        await action(ct).ConfigureAwait(false);
                    }
                    : action);
            }
            else if (!now && before == true && @for is not null)
            {
                run.Cancel();
            }
        }

        property.Changed += Handler;
    }

    /// <summary>Runs <paramref name="action"/> when the value turns on (true).</summary>
    /// <param name="property">The property.</param>
    /// <param name="action">What to do.</param>
    /// <param name="for">How long it must stay on first.</param>
    /// <param name="mode">What happens when it fires again while running.</param>
    public static void WhenOn(this ThingProperty<bool> property, Func<CancellationToken, Task> action, TimeSpan? @for = null, RunMode mode = RunMode.Restart) =>
        property.When(static v => v, action, @for, mode);

    /// <summary>Executes <paramref name="command"/> when the value turns on (true).</summary>
    /// <param name="property">The property.</param>
    /// <param name="command">The command to execute.</param>
    /// <param name="for">How long it must stay on first.</param>
    /// <param name="mode">What happens when it fires again while running.</param>
    public static void WhenOn(this ThingProperty<bool> property, CommandCall command, TimeSpan? @for = null, RunMode mode = RunMode.Restart) =>
        property.WhenOn(command.ExecuteAsync, @for, mode);

    /// <summary>Runs <paramref name="action"/> when the value turns off (false).</summary>
    /// <param name="property">The property.</param>
    /// <param name="action">What to do.</param>
    /// <param name="for">How long it must stay off first.</param>
    /// <param name="mode">What happens when it fires again while running.</param>
    public static void WhenOff(this ThingProperty<bool> property, Func<CancellationToken, Task> action, TimeSpan? @for = null, RunMode mode = RunMode.Restart) =>
        property.When(static v => !v, action, @for, mode);

    /// <summary>Executes <paramref name="command"/> when the value turns off (false).</summary>
    /// <param name="property">The property.</param>
    /// <param name="command">The command to execute.</param>
    /// <param name="for">How long it must stay off first.</param>
    /// <param name="mode">What happens when it fires again while running.</param>
    public static void WhenOff(this ThingProperty<bool> property, CommandCall command, TimeSpan? @for = null, RunMode mode = RunMode.Restart) =>
        property.WhenOff(command.ExecuteAsync, @for, mode);

    /// <summary>Runs <paramref name="action"/> when the value goes above <paramref name="threshold"/>.</summary>
    /// <param name="property">The property.</param>
    /// <param name="threshold">The threshold, in the property's unit.</param>
    /// <param name="action">What to do.</param>
    /// <param name="for">How long it must stay above first.</param>
    /// <param name="mode">What happens when it fires again while running.</param>
    public static void WhenOver(this ThingProperty<double> property, double threshold, Func<CancellationToken, Task> action, TimeSpan? @for = null, RunMode mode = RunMode.Restart) =>
        property.When(v => v > threshold, action, @for, mode);

    /// <summary>Runs <paramref name="action"/> when the value goes above <paramref name="threshold"/>.</summary>
    /// <param name="property">The property.</param>
    /// <param name="threshold">The threshold, in the property's unit.</param>
    /// <param name="action">What to do.</param>
    /// <param name="for">How long it must stay above first.</param>
    /// <param name="mode">What happens when it fires again while running.</param>
    public static void WhenOver(this ThingProperty<double?> property, double threshold, Func<CancellationToken, Task> action, TimeSpan? @for = null, RunMode mode = RunMode.Restart) =>
        property.When(v => v > threshold, action, @for, mode);

    /// <summary>Runs <paramref name="action"/> when the value goes below <paramref name="threshold"/>.</summary>
    /// <param name="property">The property.</param>
    /// <param name="threshold">The threshold, in the property's unit.</param>
    /// <param name="action">What to do.</param>
    /// <param name="for">How long it must stay below first.</param>
    /// <param name="mode">What happens when it fires again while running.</param>
    public static void WhenUnder(this ThingProperty<double> property, double threshold, Func<CancellationToken, Task> action, TimeSpan? @for = null, RunMode mode = RunMode.Restart) =>
        property.When(v => v < threshold, action, @for, mode);

    /// <summary>Runs <paramref name="action"/> when the value goes below <paramref name="threshold"/>.</summary>
    /// <param name="property">The property.</param>
    /// <param name="threshold">The threshold, in the property's unit.</param>
    /// <param name="action">What to do.</param>
    /// <param name="for">How long it must stay below first.</param>
    /// <param name="mode">What happens when it fires again while running.</param>
    public static void WhenUnder(this ThingProperty<double?> property, double threshold, Func<CancellationToken, Task> action, TimeSpan? @for = null, RunMode mode = RunMode.Restart) =>
        property.When(v => v < threshold, action, @for, mode);

    /// <summary>Runs <paramref name="action"/> every time the event happens.</summary>
    /// <param name="thingEvent">The event.</param>
    /// <param name="action">What to do.</param>
    /// <param name="mode">What happens when it fires again while running.</param>
    public static void When(this ThingEvent thingEvent, Func<CancellationToken, Task> action, RunMode mode = RunMode.Restart)
    {
        ArgumentNullException.ThrowIfNull(thingEvent);
        AutomationRun run = Run(thingEvent.Thing, thingEvent.Name, mode);
        void Handler() => run.Start(action);
        thingEvent.Raised += Handler;
    }

    /// <summary>Executes <paramref name="command"/> every time the event happens.</summary>
    /// <param name="thingEvent">The event.</param>
    /// <param name="command">The command to execute.</param>
    /// <param name="mode">What happens when it fires again while running.</param>
    public static void When(this ThingEvent thingEvent, CommandCall command, RunMode mode = RunMode.Restart) =>
        thingEvent.When(command.ExecuteAsync, mode);

    /// <summary>Executes <paramref name="command"/> every time the event happens, ignoring the payload.</summary>
    /// <typeparam name="T">The payload type.</typeparam>
    /// <param name="thingEvent">The event.</param>
    /// <param name="command">The command to execute.</param>
    /// <param name="mode">What happens when it fires again while running.</param>
    public static void When<T>(this ThingEvent<T> thingEvent, CommandCall command, RunMode mode = RunMode.Restart) =>
        thingEvent.When((_, ct) => command.ExecuteAsync(ct), mode);

    /// <summary>Runs <paramref name="action"/> with the payload every time the event happens.</summary>
    /// <typeparam name="T">The payload type.</typeparam>
    /// <param name="thingEvent">The event.</param>
    /// <param name="action">What to do.</param>
    /// <param name="mode">What happens when it fires again while running.</param>
    public static void When<T>(this ThingEvent<T> thingEvent, Func<T, CancellationToken, Task> action, RunMode mode = RunMode.Restart)
    {
        ArgumentNullException.ThrowIfNull(thingEvent);
        AutomationRun run = Run(thingEvent.Thing, thingEvent.Name, mode);
        void Handler(T payload) => run.Start(ct => action(payload, ct));
        thingEvent.Raised += Handler;
    }

    private static AutomationRun Run<T>(ThingProperty<T> property, string trigger, RunMode mode) =>
        Run(property.Thing, $"{property.Name} {trigger}", mode);

    private static AutomationRun Run(Thing thing, string trigger, RunMode mode)
    {
        ArgumentNullException.ThrowIfNull(thing);
        SerenityRuntime runtime = thing.Registry.Runtime
            ?? throw new InvalidOperationException("Triggers are set up in IAutomation.Start, once the runtime runs.");
        return new AutomationRun($"{thing.Name} {trigger}", mode, runtime);
    }
}
