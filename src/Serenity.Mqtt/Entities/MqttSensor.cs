using Serenity.Runtime;
using Serenity.Things;

namespace Serenity.Mqtt;

/// <summary>A numeric sensor in HA (a value Serenity computes or reads elsewhere).</summary>
public sealed class MqttSensor : MqttEntity
{
    private readonly string? _unit;
    private readonly string? _deviceClass;
    private readonly string? _stateClass;

    internal MqttSensor(MqttEntities owner, string objectId, string name, string? unit, string? deviceClass, string? stateClass)
        : base(owner, "sensor", objectId, name) => (_unit, _deviceClass, _stateClass) = (unit, deviceClass, stateClass);

    /// <summary>The value HA shows.</summary>
    public ThingProperty<double> State => GetProperty<double>("State");

    /// <summary>Sets the value (as an action).</summary>
    /// <param name="value">The value.</param>
    public CommandCall Set(double value) => Call("Set", value);

    /// <summary>Sets the value.</summary>
    /// <param name="value">The value.</param>
    /// <param name="cancellationToken">Cancels publishing.</param>
    public Task SetAsync(double value, CancellationToken cancellationToken = default) => Set(value).ExecuteAsync(cancellationToken);

    internal override void Configure(Dictionary<string, object?> config)
    {
        config["state_topic"] = "~/state";
        config["unit_of_measurement"] = _unit;
        config["device_class"] = _deviceClass;
        config["state_class"] = _stateClass ?? (_unit is null ? null : "measurement");
    }

    internal override Task OnMessageAsync(string topic, string payload)
    {
        if (topic == "state" && ParseNumber(payload) is { } value)
        {
            Report(Values.Of("State", value));
        }

        return Task.CompletedTask;
    }

    internal override async Task ExecuteAsync(string command, IReadOnlyList<object?> arguments, CancellationToken cancellationToken)
    {
        double value = command == "Set" ? Convert.ToDouble(arguments[0], System.Globalization.CultureInfo.InvariantCulture) : throw Unknown(command);
        await PublishAsync("state", Number(value), cancellationToken).ConfigureAwait(false);
        Report(Values.Of("State", value));
    }

    internal override Task PublishCurrentAsync(CancellationToken cancellationToken) =>
        Current("State") is { Status: ValueStatus.Available, Value: double v } ? PublishAsync("state", Number(v), cancellationToken) : Task.CompletedTask;
}
