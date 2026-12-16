using Serenity.Runtime;
using Serenity.Things;

namespace Serenity.Mqtt;

/// <summary>A text you edit in HA (a message for a display, a name); the last text survives restarts.</summary>
public sealed class MqttText : MqttEntity
{
    private readonly int _maxLength;

    internal MqttText(MqttEntities owner, string objectId, string name, int maxLength)
        : base(owner, "text", objectId, name) => _maxLength = maxLength;

    /// <summary>The text.</summary>
    public ThingProperty<string> State => GetProperty<string>("State");

    /// <summary>Sets the text (as an action).</summary>
    /// <param name="value">The text.</param>
    public CommandCall Set(string value) => Call("Set", value);

    /// <summary>Sets the text.</summary>
    /// <param name="value">The text.</param>
    /// <param name="cancellationToken">Cancels publishing.</param>
    public Task SetAsync(string value, CancellationToken cancellationToken = default) => Set(value).ExecuteAsync(cancellationToken);

    internal override void Configure(Dictionary<string, object?> config)
    {
        config["state_topic"] = "~/state";
        config["command_topic"] = "~/set";
        config["max"] = _maxLength;
    }

    internal override Task OnMessageAsync(string topic, string payload) => topic switch
    {
        "state" => Restored(payload),
        "set" => SetTextAsync(payload, CancellationToken.None),
        _ => Task.CompletedTask,
    };

    internal override Task ExecuteAsync(string command, IReadOnlyList<object?> arguments, CancellationToken cancellationToken) =>
        command == "Set" ? SetTextAsync(arguments[0] as string ?? string.Empty, cancellationToken) : throw Unknown(command);

    internal override Task ApplyDefaultAsync(CancellationToken cancellationToken) =>
        Has("State") ? Task.CompletedTask : SetTextAsync(string.Empty, cancellationToken);

    internal override Task PublishCurrentAsync(CancellationToken cancellationToken) =>
        Current("State") is { Status: ValueStatus.Available, Value: string v } ? PublishAsync("state", v, cancellationToken) : Task.CompletedTask;

    private async Task SetTextAsync(string value, CancellationToken cancellationToken)
    {
        value = value.Length > _maxLength ? value[.._maxLength] : value;
        await PublishAsync("state", value, cancellationToken).ConfigureAwait(false);
        Report(Values.Of("State", value));
    }

    private Task Restored(string value)
    {
        Report(Values.Of("State", value));
        return Task.CompletedTask;
    }
}
