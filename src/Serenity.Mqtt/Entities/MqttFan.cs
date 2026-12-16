using Serenity.Things;

namespace Serenity.Mqtt;

/// <summary>A fan in HA with a speed in percent (a ventilation unit your code drives).</summary>
public sealed class MqttFan : LevelEntity
{
    internal MqttFan(MqttEntities owner, string objectId, string name)
        : base(owner, "fan", objectId, name, "Percentage", "percentage_state_topic", "percentage_command_topic")
    {
    }

    /// <summary>The speed in percent.</summary>
    public ThingProperty<int?> Percentage => LevelProperty;

    /// <summary>Turns it on, at a speed when given (as an action).</summary>
    /// <param name="percentage">0-100.</param>
    public CommandCall TurnOn(int? percentage = null) => Call("TurnOn", percentage);

    /// <summary>Turns it off (as an action).</summary>
    public CommandCall TurnOff() => Call("TurnOff");

    /// <summary>Turns it on, at a speed when given.</summary>
    /// <param name="percentage">0-100.</param>
    /// <param name="cancellationToken">Cancels publishing.</param>
    public Task TurnOnAsync(int? percentage = null, CancellationToken cancellationToken = default) => TurnOn(percentage).ExecuteAsync(cancellationToken);

    /// <summary>Turns it off.</summary>
    /// <param name="cancellationToken">Cancels publishing.</param>
    public Task TurnOffAsync(CancellationToken cancellationToken = default) => TurnOff().ExecuteAsync(cancellationToken);
}
