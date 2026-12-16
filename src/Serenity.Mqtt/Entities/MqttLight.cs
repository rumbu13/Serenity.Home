using Serenity.Things;

namespace Serenity.Mqtt;

/// <summary>A dimmable light in HA: a group of real lights, or a virtual one your code drives.</summary>
public sealed class MqttLight : LevelEntity
{
    internal MqttLight(MqttEntities owner, string objectId, string name)
        : base(owner, "light", objectId, name, "Brightness", "brightness_state_topic", "brightness_command_topic")
    {
    }

    /// <summary>The brightness in percent.</summary>
    public ThingProperty<int?> Brightness => LevelProperty;

    /// <summary>Turns it on, at a brightness when given (as an action).</summary>
    /// <param name="brightnessPct">0-100.</param>
    public CommandCall TurnOn(int? brightnessPct = null) => Call("TurnOn", brightnessPct);

    /// <summary>Turns it off (as an action).</summary>
    public CommandCall TurnOff() => Call("TurnOff");

    /// <summary>Turns it on, at a brightness when given.</summary>
    /// <param name="brightnessPct">0-100.</param>
    /// <param name="cancellationToken">Cancels publishing.</param>
    public Task TurnOnAsync(int? brightnessPct = null, CancellationToken cancellationToken = default) => TurnOn(brightnessPct).ExecuteAsync(cancellationToken);

    /// <summary>Turns it off.</summary>
    /// <param name="cancellationToken">Cancels publishing.</param>
    public Task TurnOffAsync(CancellationToken cancellationToken = default) => TurnOff().ExecuteAsync(cancellationToken);

    internal override void Configure(Dictionary<string, object?> config)
    {
        base.Configure(config);
        config["brightness_scale"] = 100;
        config["on_command_type"] = "brightness";
    }
}
