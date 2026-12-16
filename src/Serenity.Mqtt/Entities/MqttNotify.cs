using Serenity.Things;

namespace Serenity.Mqtt;

/// <summary>A notify entity in HA: HA automations send it messages (<c>notify.send_message</c>), Serenity gets <see cref="Received"/>.</summary>
public sealed class MqttNotify : MqttEntity
{
    internal MqttNotify(MqttEntities owner, string objectId, string name)
        : base(owner, "notify", objectId, name)
    {
    }

    /// <summary>Raised with each message HA sends.</summary>
    public ThingEvent<string> Received => GetEvent<string>("Received");

    internal override void Configure(Dictionary<string, object?> config) => config["command_topic"] = "~/send";

    internal override Task OnMessageAsync(string topic, string payload)
    {
        if (topic == "send")
        {
            Raise("Received", payload);
        }

        return Task.CompletedTask;
    }

    internal override Task ExecuteAsync(string command, IReadOnlyList<object?> arguments, CancellationToken cancellationToken) => throw Unknown(command);
}
