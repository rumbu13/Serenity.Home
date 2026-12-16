using Serenity.Runtime;
using Serenity.Things;

namespace Serenity.Mqtt;

/// <summary>A lock in HA; your code drives the real lock and can report jams.</summary>
public sealed class MqttLock : MqttEntity
{
    internal MqttLock(MqttEntities owner, string objectId, string name)
        : base(owner, "lock", objectId, name)
    {
    }

    /// <summary>Locked, unlocked, open or jammed.</summary>
    public ThingProperty<LockState> State => GetProperty<LockState>("State");

    /// <summary>Locks it (as an action).</summary>
    public CommandCall Lock() => Call("Lock");

    /// <summary>Unlocks it (as an action).</summary>
    public CommandCall Unlock() => Call("Unlock");

    /// <summary>Opens (unlatches) it (as an action).</summary>
    public CommandCall Open() => Call("Open");

    /// <summary>Locks it.</summary>
    /// <param name="cancellationToken">Cancels publishing.</param>
    public Task LockAsync(CancellationToken cancellationToken = default) => Lock().ExecuteAsync(cancellationToken);

    /// <summary>Unlocks it.</summary>
    /// <param name="cancellationToken">Cancels publishing.</param>
    public Task UnlockAsync(CancellationToken cancellationToken = default) => Unlock().ExecuteAsync(cancellationToken);

    /// <summary>Opens (unlatches) it.</summary>
    /// <param name="cancellationToken">Cancels publishing.</param>
    public Task OpenAsync(CancellationToken cancellationToken = default) => Open().ExecuteAsync(cancellationToken);

    /// <summary>Reports the real state, when your code knows it (a jam).</summary>
    /// <param name="state">The state.</param>
    /// <param name="cancellationToken">Cancels publishing.</param>
    public Task ReportAsync(LockState state, CancellationToken cancellationToken = default) => SetAsync((string)ValueConverter.ToNeutral(state)!, cancellationToken);

    internal override void Configure(Dictionary<string, object?> config)
    {
        config["state_topic"] = "~/state";
        config["command_topic"] = "~/set";
        config["payload_open"] = "OPEN";
    }

    internal override Task OnMessageAsync(string topic, string payload) => topic switch
    {
        "set" => payload switch
        {
            "LOCK" => SetAsync("LOCKED", CancellationToken.None),
            "UNLOCK" => SetAsync("UNLOCKED", CancellationToken.None),
            "OPEN" => SetAsync("OPEN", CancellationToken.None),
            _ => Task.CompletedTask,
        },
        "state" when payload is "LOCKED" or "UNLOCKED" or "OPEN" or "JAMMED" => Restored(payload),
        _ => Task.CompletedTask,
    };

    internal override Task ExecuteAsync(string command, IReadOnlyList<object?> arguments, CancellationToken cancellationToken) => command switch
    {
        "Lock" => SetAsync("LOCKED", cancellationToken),
        "Unlock" => SetAsync("UNLOCKED", cancellationToken),
        "Open" => SetAsync("OPEN", cancellationToken),
        _ => throw Unknown(command),
    };

    internal override Task ApplyDefaultAsync(CancellationToken cancellationToken) =>
        Has("State") ? Task.CompletedTask : SetAsync("LOCKED", cancellationToken);

    internal override Task PublishCurrentAsync(CancellationToken cancellationToken) =>
        Current("State") is { Status: ValueStatus.Available, Value: string v } ? PublishAsync("state", v, cancellationToken) : Task.CompletedTask;

    private async Task SetAsync(string state, CancellationToken cancellationToken)
    {
        await PublishAsync("state", state, cancellationToken).ConfigureAwait(false);
        Report(Values.Of("State", state));
    }

    private Task Restored(string state)
    {
        Report(Values.Of("State", state));
        return Task.CompletedTask;
    }
}
