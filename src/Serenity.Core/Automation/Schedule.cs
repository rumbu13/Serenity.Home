using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Serenity.Runtime;
using Serenity.Things;

namespace Serenity.Automation;

/// <summary>
/// Time triggers. Take it in an automation's constructor and set them up in <c>Start</c>:
/// <c>schedule.Daily(new(7, 0), heating.TurnOn())</c>, <c>schedule.Every(TimeSpan.FromMinutes(5), ...)</c>,
/// <c>schedule.AtSunset(porch.TurnOn(), offset: TimeSpan.FromMinutes(-15))</c>.
/// Times are in the house's time zone (<see cref="LocationOptions.TimeZone"/>), across daylight saving changes:
/// a time skipped in spring runs right after the gap, a time repeated in autumn runs once.
/// </summary>
public sealed partial class Schedule
{
    private readonly ThingRegistry _registry;
    private readonly LocationOptions _location;
    private readonly ILogger _logger;

    /// <summary>Creates the schedule.</summary>
    /// <param name="registry">The model's registry (it leads to the running runtime).</param>
    /// <param name="location">Where the house is.</param>
    /// <param name="logger">Logging.</param>
    public Schedule(ThingRegistry registry, IOptions<LocationOptions> location, ILogger<Schedule> logger)
    {
        ArgumentNullException.ThrowIfNull(location);
        _registry = registry;
        _location = location.Value;
        _logger = logger;
        Zone = string.IsNullOrWhiteSpace(_location.TimeZone) ? TimeZoneInfo.Local : TimeZoneInfo.FindSystemTimeZoneById(_location.TimeZone);
    }

    /// <summary>The house's time zone.</summary>
    public TimeZoneInfo Zone { get; }

    /// <summary>The current time in the house's time zone.</summary>
    public DateTimeOffset Now => TimeZoneInfo.ConvertTime(Runtime.TimeProvider.GetUtcNow(), Zone);

    private SerenityRuntime Runtime => _registry.Runtime
        ?? throw new InvalidOperationException("Time triggers are set up in IAutomation.Start, once the runtime runs.");

    /// <summary>Runs <paramref name="action"/> every day at <paramref name="time"/>, or only on <paramref name="days"/>.</summary>
    /// <param name="time">The local time, e.g. <c>new(7, 0)</c>.</param>
    /// <param name="action">What to do.</param>
    /// <param name="days">The days to run on; all when empty (<c>[DayOfWeek.Saturday, DayOfWeek.Sunday]</c>).</param>
    /// <param name="mode">What happens when it fires again while running.</param>
    public void Daily(TimeOnly time, Func<CancellationToken, Task> action, IReadOnlyCollection<DayOfWeek>? days = null, RunMode mode = RunMode.Restart) =>
        Start($"daily {time:HH\\:mm}", after => NextDaily(after, time, days), action, mode);

    /// <summary>Executes <paramref name="command"/> every day at <paramref name="time"/>, or only on <paramref name="days"/>.</summary>
    /// <param name="time">The local time, e.g. <c>new(7, 0)</c>.</param>
    /// <param name="command">The command to execute.</param>
    /// <param name="days">The days to run on; all when empty.</param>
    /// <param name="mode">What happens when it fires again while running.</param>
    public void Daily(TimeOnly time, CommandCall command, IReadOnlyCollection<DayOfWeek>? days = null, RunMode mode = RunMode.Restart) =>
        Daily(time, command.ExecuteAsync, days, mode);

    /// <summary>Runs <paramref name="action"/> every <paramref name="interval"/>, the first time one interval from now.</summary>
    /// <param name="interval">The interval, at least one second.</param>
    /// <param name="action">What to do.</param>
    /// <param name="mode">What happens when it fires again while running (default: skip while the previous run is going).</param>
    public void Every(TimeSpan interval, Func<CancellationToken, Task> action, RunMode mode = RunMode.Ignore)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(interval, TimeSpan.FromSeconds(1));
        Start($"every {interval}", after => after + interval, action, mode);
    }

    /// <summary>Executes <paramref name="command"/> every <paramref name="interval"/>.</summary>
    /// <param name="interval">The interval, at least one second.</param>
    /// <param name="command">The command to execute.</param>
    /// <param name="mode">What happens when it fires again while running.</param>
    public void Every(TimeSpan interval, CommandCall command, RunMode mode = RunMode.Ignore) =>
        Every(interval, command.ExecuteAsync, mode);

    /// <summary>Runs <paramref name="action"/> every day at sunrise, plus <paramref name="offset"/> (negative: before).</summary>
    /// <param name="action">What to do.</param>
    /// <param name="offset">Minutes before (negative) or after sunrise.</param>
    /// <param name="mode">What happens when it fires again while running.</param>
    public void AtSunrise(Func<CancellationToken, Task> action, TimeSpan offset = default, RunMode mode = RunMode.Restart) =>
        Start($"sunrise{Offset(offset)}", after => NextSun(after, offset, rising: true), action, mode);

    /// <summary>Executes <paramref name="command"/> every day at sunrise, plus <paramref name="offset"/>.</summary>
    /// <param name="command">The command to execute.</param>
    /// <param name="offset">Minutes before (negative) or after sunrise.</param>
    /// <param name="mode">What happens when it fires again while running.</param>
    public void AtSunrise(CommandCall command, TimeSpan offset = default, RunMode mode = RunMode.Restart) =>
        AtSunrise(command.ExecuteAsync, offset, mode);

    /// <summary>Runs <paramref name="action"/> every day at sunset, plus <paramref name="offset"/> (negative: before).</summary>
    /// <param name="action">What to do.</param>
    /// <param name="offset">Minutes before (negative) or after sunset.</param>
    /// <param name="mode">What happens when it fires again while running.</param>
    public void AtSunset(Func<CancellationToken, Task> action, TimeSpan offset = default, RunMode mode = RunMode.Restart) =>
        Start($"sunset{Offset(offset)}", after => NextSun(after, offset, rising: false), action, mode);

    /// <summary>Executes <paramref name="command"/> every day at sunset, plus <paramref name="offset"/>.</summary>
    /// <param name="command">The command to execute.</param>
    /// <param name="offset">Minutes before (negative) or after sunset.</param>
    /// <param name="mode">What happens when it fires again while running.</param>
    public void AtSunset(CommandCall command, TimeSpan offset = default, RunMode mode = RunMode.Restart) =>
        AtSunset(command.ExecuteAsync, offset, mode);

    /// <summary>Today's sunrise in the house's time zone; <see langword="null"/> when there is none.</summary>
    public DateTimeOffset? Sunrise(DateOnly? date = null) => Sun(date ?? DateOnly.FromDateTime(Now.DateTime), rising: true);

    /// <summary>Today's sunset in the house's time zone; <see langword="null"/> when there is none.</summary>
    public DateTimeOffset? Sunset(DateOnly? date = null) => Sun(date ?? DateOnly.FromDateTime(Now.DateTime), rising: false);

    /// <summary>Whether the sun is down now (between sunset and sunrise).</summary>
    public bool IsDark()
    {
        DateTimeOffset now = Now;
        return now < Sunrise() || now > Sunset();
    }

    /// <summary>The next daily occurrence strictly after <paramref name="after"/> (in any offset).</summary>
    /// <param name="after">The time to search from.</param>
    /// <param name="time">The local time of day.</param>
    /// <param name="days">The days to run on; all when empty.</param>
    public DateTimeOffset NextDaily(DateTimeOffset after, TimeOnly time, IReadOnlyCollection<DayOfWeek>? days = null)
    {
        DateOnly date = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(after, Zone).DateTime);
        for (int i = 0; i < 8; i++, date = date.AddDays(1))
        {
            if (days is { Count: > 0 } && !days.Contains(date.DayOfWeek))
            {
                continue;
            }

            DateTimeOffset candidate = Local(date.ToDateTime(time));
            if (candidate > after)
            {
                return candidate;
            }
        }

        throw new InvalidOperationException("No day to run on.");
    }

    /// <summary>
    /// A local date and time as an instant: a time skipped by daylight saving moves to just after the gap, a repeated
    /// one is the first occurrence.
    /// </summary>
    private DateTimeOffset Local(DateTime local)
    {
        while (Zone.IsInvalidTime(local))
        {
            local = local.AddMinutes(1);
        }

        TimeSpan offset = Zone.IsAmbiguousTime(local) ? Zone.GetAmbiguousTimeOffsets(local).Max() : Zone.GetUtcOffset(local);
        return new DateTimeOffset(local, offset);
    }

    private DateTimeOffset NextSun(DateTimeOffset after, TimeSpan offset, bool rising)
    {
        DateOnly date = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(after, Zone).DateTime);
        for (int i = 0; i < 400; i++, date = date.AddDays(1))
        {
            if (Sun(date, rising) is { } sun && sun + offset > after)
            {
                return sun + offset;
            }
        }

        throw new InvalidOperationException("The sun never rises or sets here.");
    }

    private DateTimeOffset? Sun(DateOnly date, bool rising)
    {
        if (_location is not { Latitude: { } latitude, Longitude: { } longitude })
        {
            throw new InvalidOperationException("Sunrise and sunset need Serenity:Location:Latitude and Longitude.");
        }

        return rising ? SunCalculator.Sunrise(date, latitude, longitude, Zone) : SunCalculator.Sunset(date, latitude, longitude, Zone);
    }

    private static string Offset(TimeSpan offset) =>
        offset == TimeSpan.Zero ? string.Empty : $" {(offset < TimeSpan.Zero ? '-' : '+')}{offset.Duration():hh\\:mm}";

    private void Start(string name, Func<DateTimeOffset, DateTimeOffset> next, Func<CancellationToken, Task> action, RunMode mode)
    {
        ArgumentNullException.ThrowIfNull(action);
        SerenityRuntime runtime = Runtime;
        DateTimeOffset first = next(runtime.TimeProvider.GetUtcNow()); // fails here, in Start, when misconfigured
        AutomationRun run = new(name, mode, runtime);
        _ = Task.Run(() => LoopAsync(name, first, next, action, run, runtime), CancellationToken.None);
    }

    private async Task LoopAsync(string name, DateTimeOffset due, Func<DateTimeOffset, DateTimeOffset> next, Func<CancellationToken, Task> action, AutomationRun run, SerenityRuntime runtime)
    {
        try
        {
            while (!runtime.Stopping.IsCancellationRequested)
            {
                DateTimeOffset localDue = TimeZoneInfo.ConvertTime(due, Zone);
                LogNext(_logger, name, localDue);
                TimeSpan wait = due - runtime.TimeProvider.GetUtcNow();
                if (wait > TimeSpan.Zero)
                {
                    await Task.Delay(wait, runtime.TimeProvider, runtime.Stopping).ConfigureAwait(false);
                }

                run.Start(action);

                // From the due time, not from now: a late wake-up doesn't push the schedule.
                due = next(due);
            }
        }
        catch (OperationCanceledException) when (runtime.Stopping.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            LogLoopFailed(_logger, name, ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Schedule {Name}: next at {Due}")]
    private static partial void LogNext(ILogger logger, string name, DateTimeOffset due);

    [LoggerMessage(Level = LogLevel.Error, Message = "Schedule {Name} stopped")]
    private static partial void LogLoopFailed(ILogger logger, string name, Exception exception);
}
