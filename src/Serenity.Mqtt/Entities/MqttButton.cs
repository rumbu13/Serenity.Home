using Serenity.Things;

namespace Serenity.Mqtt;

/// <summary>A button in HA: pressing it raises <see cref="Pressed"/> (run a scene, restart something).</summary>
public sealed class MqttButton : MqttEntity
{
    private readonly string? _icon;

    internal MqttButton(MqttEntities owner, string objectId, string name, string? icon)
        : base(owner, "button", objectId, name) => _icon = icon;

    /// <summary>Raised when the button is pressed, in HA or with <see cref="Press"/>.</summary>
    public ThingEvent Pressed => GetEvent("Pressed");

    /// <summary>Presses it (as an action).</summary>
    public CommandCall Press() => Call("Press");

    /// <summary>Presses it.</summary>
    /// <param name="cancellationToken">Cancels the press.</param>
    public Task PressAsync(CancellationToken cancellationToken = default) => Press().ExecuteAsync(cancellationToken);

    internal override void Configure(Dictionary<string, object?> config)
    {
        config["command_topic"] = "~/press";
        config["icon"] = _icon;
    }

    internal override Task OnMessageAsync(string topic, string payload)
    {
        if (topic == "press")
        {
            Raise("Pressed");
        }

        return Task.CompletedTask;
    }

    internal override Task ExecuteAsync(string command, IReadOnlyList<object?> arguments, CancellationToken cancellationToken)
    {
        Raise(command == "Press" ? "Pressed" : throw Unknown(command));
        return Task.CompletedTask;
    }
}
