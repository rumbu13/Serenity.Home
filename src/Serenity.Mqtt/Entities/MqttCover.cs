namespace Serenity.Mqtt;

/// <summary>A cover in HA (blinds, shutters, a gate) with a position; your code drives the real motor.</summary>
public sealed class MqttCover : OpeningEntity
{
    private readonly string? _deviceClass;

    internal MqttCover(MqttEntities owner, string objectId, string name, string? deviceClass)
        : base(owner, "cover", objectId, name) => _deviceClass = deviceClass;

    internal override void Configure(Dictionary<string, object?> config)
    {
        base.Configure(config);
        config["device_class"] = _deviceClass;
    }
}
