namespace Serenity.Mqtt;

/// <summary>A valve in HA (garden water, heating) with a position; your code drives the real valve.</summary>
public sealed class MqttValve : OpeningEntity
{
    private readonly string? _deviceClass;

    internal MqttValve(MqttEntities owner, string objectId, string name, string? deviceClass)
        : base(owner, "valve", objectId, name) => _deviceClass = deviceClass;

    internal override void Configure(Dictionary<string, object?> config)
    {
        base.Configure(config);
        config["reports_position"] = true;
        config["device_class"] = _deviceClass;
    }
}
