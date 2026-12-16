using System.Text.Json;
using Serenity.Things;

namespace Serenity.Mqtt;

/// <summary>An event entity in HA: Serenity fires it (<c>doorbell_pattern</c>, <c>washer_done</c>) and HA automations can react.</summary>
public sealed class MqttEvent : MqttEntity
{
    private readonly IReadOnlyList<string> _types;

    internal MqttEvent(MqttEntities owner, string objectId, string name, IReadOnlyList<string> types)
        : base(owner, "event", objectId, name) =>
        _types = types is { Count: > 0 } ? types : throw new ArgumentException("An event needs its event types.", nameof(types));

    /// <summary>Raised in Serenity too when the event is fired, with its type.</summary>
    public ThingEvent<string> Fired => GetEvent<string>("Fired");

    /// <summary>Fires the event (as an action).</summary>
    /// <param name="type">One of the event types.</param>
    public CommandCall Fire(string type) => Call("Fire", type);

    /// <summary>Fires the event.</summary>
    /// <param name="type">One of the event types.</param>
    /// <param name="cancellationToken">Cancels publishing.</param>
    public Task FireAsync(string type, CancellationToken cancellationToken = default) => Fire(type).ExecuteAsync(cancellationToken);

    internal override void Configure(Dictionary<string, object?> config)
    {
        config["state_topic"] = "~/event";
        config["event_types"] = _types;
    }

    internal override Task OnMessageAsync(string topic, string payload) => Task.CompletedTask;

    internal override async Task ExecuteAsync(string command, IReadOnlyList<object?> arguments, CancellationToken cancellationToken)
    {
        string type = command == "Fire" && arguments[0] is string t && _types.Contains(t)
            ? t
            : throw new ArgumentException($"Event types are {string.Join(", ", _types)}.");
        await PublishAsync("event", JsonSerializer.Serialize(new Dictionary<string, string> { ["event_type"] = type }), cancellationToken, retain: false).ConfigureAwait(false);
        Raise("Fired", type);
    }
}
