namespace Serenity.Mqtt;

/// <summary>A siren in HA (an alarm Serenity sounds through whatever speakers your code drives).</summary>
public sealed class MqttSiren : OnOffEntity
{
    internal MqttSiren(MqttEntities owner, string objectId, string name)
        : base(owner, "siren", objectId, name)
    {
    }

    /// <summary>Turns it on (as an action).</summary>
    public Things.CommandCall TurnOn() => Call("TurnOn");

    /// <summary>Turns it off (as an action).</summary>
    public Things.CommandCall TurnOff() => Call("TurnOff");

    /// <summary>Turns it on.</summary>
    /// <param name="cancellationToken">Cancels publishing.</param>
    public Task TurnOnAsync(CancellationToken cancellationToken = default) => TurnOn().ExecuteAsync(cancellationToken);

    /// <summary>Turns it off.</summary>
    /// <param name="cancellationToken">Cancels publishing.</param>
    public Task TurnOffAsync(CancellationToken cancellationToken = default) => TurnOff().ExecuteAsync(cancellationToken);
}
