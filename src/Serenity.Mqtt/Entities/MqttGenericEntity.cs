using Serenity.Runtime;
using Serenity.Things;

namespace Serenity.Mqtt;

/// <summary>A message on a generic entity's topic.</summary>
/// <param name="Topic">The topic under the entity's base topic, e.g. <c>mode/set</c>.</param>
/// <param name="Payload">The payload.</param>
public sealed record MqttMessage(string Topic, string Payload);

/// <summary>
/// Any other HA MQTT domain (climate, vacuum, alarm_control_panel, humidifier, water_heater, lawn_mower, update, scene,
/// image, ...): you give the discovery config, with <c>~</c> for the entity's base topic (<c>"mode_command_topic": "~/mode/set"</c>),
/// publish with <see cref="PublishAsync(string, string, CancellationToken)"/>, and get every message under the topic in
/// <see cref="Received"/>; a <c>~/state</c> topic is also kept in <see cref="State"/>.
/// </summary>
public sealed class MqttGenericEntity : MqttEntity
{
    private readonly IReadOnlyDictionary<string, object?> _config;

    // What Serenity published last per topic: its own messages coming back are not commands from HA.
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> _published = new(StringComparer.Ordinal);

    internal MqttGenericEntity(MqttEntities owner, string domain, string objectId, string name, IReadOnlyDictionary<string, object?> config)
        : base(owner, domain, objectId, name) => _config = config;

    /// <summary>The last payload on <c>~/state</c>.</summary>
    public ThingProperty<string> State => GetProperty<string>("State");

    /// <summary>Every message on the entity's topics except <c>state</c> (commands from HA).</summary>
    public ThingEvent<MqttMessage> Received => GetEvent<MqttMessage>("Received");

    /// <summary>Publishes on a topic under the entity's base topic (as an action), retained.</summary>
    /// <param name="topic">The topic under the base, e.g. <c>state</c> or <c>mode</c>.</param>
    /// <param name="payload">The payload.</param>
    public CommandCall Publish(string topic, string payload) => Call("Publish", topic, payload);

    /// <summary>Publishes on a topic under the entity's base topic, retained.</summary>
    /// <param name="topic">The topic under the base, e.g. <c>state</c> or <c>mode</c>.</param>
    /// <param name="payload">The payload.</param>
    /// <param name="cancellationToken">Cancels publishing.</param>
    public Task PublishAsync(string topic, string payload, CancellationToken cancellationToken = default) => Publish(topic, payload).ExecuteAsync(cancellationToken);

    internal override void Configure(Dictionary<string, object?> config)
    {
        foreach ((string key, object? value) in _config)
        {
            config[key] = value;
        }
    }

    internal override Task OnMessageAsync(string topic, string payload)
    {
        if (topic == "state")
        {
            Report(Values.Of("State", payload));
        }
        else if (!_published.TryGetValue(topic, out string? mine) || mine != payload)
        {
            Raise("Received", Values.Json(new MqttMessage(topic, payload)));
        }

        return Task.CompletedTask;
    }

    internal override async Task ExecuteAsync(string command, IReadOnlyList<object?> arguments, CancellationToken cancellationToken)
    {
        if (command != "Publish" || arguments[0] is not string topic)
        {
            throw Unknown(command);
        }

        string payload = arguments[1] as string ?? string.Empty;
        _published[topic] = payload;
        await PublishAsync(topic, payload, cancellationToken, retain: true).ConfigureAwait(false);
        if (topic == "state")
        {
            Report(Values.Of("State", payload));
        }
    }

    internal override async Task PublishCurrentAsync(CancellationToken cancellationToken)
    {
        foreach ((string topic, string payload) in _published)
        {
            await PublishAsync(topic, payload, cancellationToken, retain: true).ConfigureAwait(false);
        }
    }
}
