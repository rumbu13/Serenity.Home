using Serenity.Runtime;
using Serenity.Things;

namespace Serenity.Mqtt;

/// <summary>Base for entities that are on or off (binary sensor, switch, siren; light and fan add a level).</summary>
public abstract class OnOffEntity : MqttEntity
{
    private protected OnOffEntity(MqttEntities owner, string domain, string objectId, string name)
        : base(owner, domain, objectId, name)
    {
    }

    /// <summary>Whether it is on.</summary>
    public ThingProperty<bool> State => GetProperty<bool>("State");

    /// <summary>Whether HA can send commands (switch, siren, light, fan; not a binary sensor).</summary>
    private protected virtual bool Commandable => true;

    internal override void Configure(Dictionary<string, object?> config)
    {
        config["state_topic"] = "~/state";
        if (Commandable)
        {
            config["command_topic"] = "~/set";
        }
    }

    internal override Task OnMessageAsync(string topic, string payload) => topic switch
    {
        "state" => Restore(payload == "ON"),
        "set" when Commandable => SetStateAsync(payload == "ON", CancellationToken.None),
        _ => Task.CompletedTask,
    };

    internal override Task ExecuteAsync(string command, IReadOnlyList<object?> arguments, CancellationToken cancellationToken) => command switch
    {
        "TurnOn" => SetStateAsync(true, cancellationToken),
        "TurnOff" => SetStateAsync(false, cancellationToken),
        "Toggle" => SetStateAsync(Current("State").Value is not true, cancellationToken),
        "Set" => SetStateAsync(arguments[0] is true, cancellationToken),
        _ => throw Unknown(command),
    };

    internal override Task ApplyDefaultAsync(CancellationToken cancellationToken) =>
        Commandable && !Has("State") ? SetStateAsync(false, cancellationToken) : Task.CompletedTask;

    internal override Task PublishCurrentAsync(CancellationToken cancellationToken) =>
        Current("State") is { Status: ValueStatus.Available, Value: bool on } ? PublishAsync("state", on ? "ON" : "OFF", cancellationToken) : Task.CompletedTask;

    private protected async Task SetStateAsync(bool on, CancellationToken cancellationToken)
    {
        await PublishAsync("state", on ? "ON" : "OFF", cancellationToken).ConfigureAwait(false);
        Report(Values.Of("State", on));
    }

    private Task Restore(bool on)
    {
        Report(Values.Of("State", on));
        return Task.CompletedTask;
    }
}
