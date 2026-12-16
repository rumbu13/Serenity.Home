using Serenity.Things;

namespace Serenity.Mqtt;

/// <summary>An on/off sensor in HA (someone home, a computed alarm, a door group).</summary>
public sealed class MqttBinarySensor : OnOffEntity
{
    private readonly string? _deviceClass;

    internal MqttBinarySensor(MqttEntities owner, string objectId, string name, string? deviceClass)
        : base(owner, "binary_sensor", objectId, name) => _deviceClass = deviceClass;

    private protected override bool Commandable => false;

    /// <summary>Sets the state (as an action).</summary>
    /// <param name="on">On or off.</param>
    public CommandCall Set(bool on) => Call("Set", on);

    /// <summary>Sets the state.</summary>
    /// <param name="on">On or off.</param>
    /// <param name="cancellationToken">Cancels publishing.</param>
    public Task SetAsync(bool on, CancellationToken cancellationToken = default) => Set(on).ExecuteAsync(cancellationToken);

    internal override void Configure(Dictionary<string, object?> config)
    {
        base.Configure(config);
        config["device_class"] = _deviceClass;
    }
}
