using System.Globalization;
using Serenity.Runtime;
using Serenity.Things;

namespace Serenity.Mqtt;

/// <summary>A number you set in HA (a threshold, a delay, a target); the last value survives restarts (retained).</summary>
public sealed class MqttNumber : MqttEntity
{
    private readonly double _min;
    private readonly double _max;
    private readonly double _step;
    private readonly string? _unit;
    private readonly bool _box;

    internal MqttNumber(MqttEntities owner, string objectId, string name, double min, double max, double step, string? unit, bool box)
        : base(owner, "number", objectId, name) => (_min, _max, _step, _unit, _box) = (min, max, step, unit, box);

    /// <summary>The value.</summary>
    public ThingProperty<double> State => GetProperty<double>("State");

    /// <summary>Sets the value (as an action).</summary>
    /// <param name="value">The value, kept within min and max.</param>
    public CommandCall Set(double value) => Call("Set", value);

    /// <summary>Sets the value.</summary>
    /// <param name="value">The value, kept within min and max.</param>
    /// <param name="cancellationToken">Cancels publishing.</param>
    public Task SetAsync(double value, CancellationToken cancellationToken = default) => Set(value).ExecuteAsync(cancellationToken);

    internal override void Configure(Dictionary<string, object?> config)
    {
        config["state_topic"] = "~/state";
        config["command_topic"] = "~/set";
        config["min"] = _min;
        config["max"] = _max;
        config["step"] = _step;
        config["unit_of_measurement"] = _unit;
        config["mode"] = _box ? "box" : "slider";
    }

    internal override Task OnMessageAsync(string topic, string payload) => (topic, ParseNumber(payload)) switch
    {
        ("state", { } value) => Restored(value),
        ("set", { } value) => SetValueAsync(value, CancellationToken.None),
        _ => Task.CompletedTask,
    };

    internal override Task ExecuteAsync(string command, IReadOnlyList<object?> arguments, CancellationToken cancellationToken) =>
        command == "Set" ? SetValueAsync(Convert.ToDouble(arguments[0], CultureInfo.InvariantCulture), cancellationToken) : throw Unknown(command);

    internal override Task ApplyDefaultAsync(CancellationToken cancellationToken) =>
        Has("State") ? Task.CompletedTask : SetValueAsync(_min, cancellationToken);

    internal override Task PublishCurrentAsync(CancellationToken cancellationToken) =>
        Current("State") is { Status: ValueStatus.Available, Value: double v } ? PublishAsync("state", Number(v), cancellationToken) : Task.CompletedTask;

    private async Task SetValueAsync(double value, CancellationToken cancellationToken)
    {
        value = Math.Clamp(value, _min, _max);
        await PublishAsync("state", Number(value), cancellationToken).ConfigureAwait(false);
        Report(Values.Of("State", value));
    }

    private Task Restored(double value)
    {
        Report(Values.Of("State", value));
        return Task.CompletedTask;
    }
}
