using System.Globalization;
using System.Text.RegularExpressions;
using Serenity.Runtime;
using Serenity.Things;

namespace Serenity.Mqtt;

/// <summary>
/// An entity Serenity publishes to Home Assistant over MQTT. It is a Thing like any other (<c>mqtt:switch.guest_mode</c>):
/// its properties have triggers, its commands work from code and from HA. Commands from HA are accepted right away:
/// the state changes, is published back, and triggers fire on it.
/// </summary>
public abstract partial class MqttEntity : Thing
{
    private protected MqttEntity(MqttEntities owner, string domain, string objectId, string name)
        : base(Checked(owner).Registry, new ThingDefinition($"mqtt:{domain}.{Valid(objectId)}", name, $"mqtt.{domain}", [], []))
    {
        Connector = owner.Connector;
        Domain = domain;
        ObjectId = objectId;
        BaseTopic = $"{Connector.Options.BaseTopic}/{domain}/{objectId}";
    }

    /// <summary>The HA domain, e.g. <c>switch</c>.</summary>
    public string Domain { get; }

    /// <summary>The object id, e.g. <c>guest_mode</c>; HA's entity id is <c>switch.guest_mode</c>.</summary>
    public string ObjectId { get; }

    /// <summary>The entity's topic, e.g. <c>serenity/switch/guest_mode</c> (<c>~</c> in its config).</summary>
    public string BaseTopic { get; }

    internal MqttConnector Connector { get; }

    /// <summary>Adds the domain's keys to the discovery config (<c>~</c> is <see cref="BaseTopic"/>).</summary>
    internal abstract void Configure(Dictionary<string, object?> config);

    /// <summary>A message on one of the entity's topics: a command from HA, or a state (echo or retained restore).</summary>
    internal abstract Task OnMessageAsync(string topic, string payload);

    /// <summary>A command from code, through the runtime.</summary>
    internal abstract Task ExecuteAsync(string command, IReadOnlyList<object?> arguments, CancellationToken cancellationToken);

    /// <summary>Sets the default state when nothing was restored from the broker (sensors have none: Unknown until set).</summary>
    internal virtual Task ApplyDefaultAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <summary>Whether the entity has a value for <paramref name="property"/> (set, or restored from the broker).</summary>
    private protected bool Has(string property) => Current(property).Status == ValueStatus.Available;

    /// <summary>Publishes the current state again (after a reconnect). Nothing to do when there is no value yet.</summary>
    internal virtual Task PublishCurrentAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private protected Task PublishAsync(string topic, string payload, CancellationToken cancellationToken, bool retain = true) =>
        Connector.PublishAsync($"{BaseTopic}/{topic}", payload, retain, cancellationToken);

    private protected void Report(params ReadOnlySpan<KeyValuePair<string, ThingValue>> values) => Connector.Report(Id, [.. values]);

    private protected void Raise(string eventName, object? payload = null) => Connector.Raise(Id, eventName, payload);

    private protected ThingValue Current(string property) => Registry.State.Get(Id, property);

    private protected static string Number(double value) => value.ToString(CultureInfo.InvariantCulture);

    private protected static double? ParseNumber(string payload) =>
        double.TryParse(payload, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) ? value : null;

    private protected static InvalidOperationException Unknown(string command) => new($"Unknown command {command}.");

    private static MqttEntities Checked(MqttEntities owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        return owner;
    }

    private static string Valid(string objectId) =>
        ObjectIdPattern().IsMatch(objectId)
            ? objectId
            : throw new ArgumentException($"'{objectId}' is not a valid object id: use lowercase letters, digits and _.", nameof(objectId));

    [GeneratedRegex("^[a-z0-9_]+$")]
    private static partial Regex ObjectIdPattern();
}
