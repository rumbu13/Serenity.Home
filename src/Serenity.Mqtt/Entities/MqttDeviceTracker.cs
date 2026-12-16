using Serenity.Runtime;
using Serenity.Things;

namespace Serenity.Mqtt;

/// <summary>A device tracker in HA: where someone or something is, decided by Serenity (a UniFi client, a car).</summary>
public sealed class MqttDeviceTracker : MqttEntity
{
    internal MqttDeviceTracker(MqttEntities owner, string objectId, string name)
        : base(owner, "device_tracker", objectId, name)
    {
    }

    /// <summary><c>home</c>, <c>not_home</c>, or an HA zone name.</summary>
    public ThingProperty<string> State => GetProperty<string>("State");

    /// <summary>Sets home or away (as an action).</summary>
    /// <param name="home">Home or away.</param>
    public CommandCall SetHome(bool home) => Call("Set", home ? "home" : "not_home");

    /// <summary>Sets a zone by name (as an action).</summary>
    /// <param name="zone">An HA zone name, or <c>home</c>/<c>not_home</c>.</param>
    public CommandCall SetZone(string zone) => Call("Set", zone);

    /// <summary>Sets home or away.</summary>
    /// <param name="home">Home or away.</param>
    /// <param name="cancellationToken">Cancels publishing.</param>
    public Task SetHomeAsync(bool home, CancellationToken cancellationToken = default) => SetHome(home).ExecuteAsync(cancellationToken);

    /// <summary>Sets a zone by name.</summary>
    /// <param name="zone">An HA zone name, or <c>home</c>/<c>not_home</c>.</param>
    /// <param name="cancellationToken">Cancels publishing.</param>
    public Task SetZoneAsync(string zone, CancellationToken cancellationToken = default) => SetZone(zone).ExecuteAsync(cancellationToken);

    internal override void Configure(Dictionary<string, object?> config)
    {
        config["state_topic"] = "~/state";
        config["payload_home"] = "home";
        config["payload_not_home"] = "not_home";
        config["source_type"] = "router";
    }

    internal override Task OnMessageAsync(string topic, string payload)
    {
        if (topic == "state")
        {
            Report(Values.Of("State", payload));
        }

        return Task.CompletedTask;
    }

    internal override async Task ExecuteAsync(string command, IReadOnlyList<object?> arguments, CancellationToken cancellationToken)
    {
        string zone = command == "Set" ? arguments[0] as string ?? "not_home" : throw Unknown(command);
        await PublishAsync("state", zone, cancellationToken).ConfigureAwait(false);
        Report(Values.Of("State", zone));
    }

    internal override Task PublishCurrentAsync(CancellationToken cancellationToken) =>
        Current("State") is { Status: ValueStatus.Available, Value: string v } ? PublishAsync("state", v, cancellationToken) : Task.CompletedTask;
}
