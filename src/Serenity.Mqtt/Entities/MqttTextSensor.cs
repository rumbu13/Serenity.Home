using Serenity.Runtime;
using Serenity.Things;

namespace Serenity.Mqtt;

/// <summary>A sensor with a text value in HA (a status, a name, a summary).</summary>
public sealed class MqttTextSensor : MqttEntity
{
    private readonly string? _icon;

    internal MqttTextSensor(MqttEntities owner, string objectId, string name, string? icon)
        : base(owner, "sensor", objectId, name) => _icon = icon;

    /// <summary>The text HA shows.</summary>
    public ThingProperty<string> State => GetProperty<string>("State");

    /// <summary>Sets the text (as an action).</summary>
    /// <param name="value">The text, at most 255 characters.</param>
    public CommandCall Set(string value) => Call("Set", value);

    /// <summary>Sets the text.</summary>
    /// <param name="value">The text, at most 255 characters.</param>
    /// <param name="cancellationToken">Cancels publishing.</param>
    public Task SetAsync(string value, CancellationToken cancellationToken = default) => Set(value).ExecuteAsync(cancellationToken);

    internal override void Configure(Dictionary<string, object?> config)
    {
        config["state_topic"] = "~/state";
        config["icon"] = _icon;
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
        string value = command == "Set" ? arguments[0] as string ?? string.Empty : throw Unknown(command);
        await PublishAsync("state", value, cancellationToken).ConfigureAwait(false);
        Report(Values.Of("State", value));
    }

    internal override Task PublishCurrentAsync(CancellationToken cancellationToken) =>
        Current("State") is { Status: ValueStatus.Available, Value: string v } ? PublishAsync("state", v, cancellationToken) : Task.CompletedTask;
}
