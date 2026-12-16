using Serenity.Things;

namespace Serenity.Mqtt;

/// <summary>A switch in HA: toggle it from HA or code; triggers on <see cref="OnOffEntity.State"/> react (guest mode, vacation).</summary>
public sealed class MqttSwitch : OnOffEntity
{
    private readonly string? _icon;

    internal MqttSwitch(MqttEntities owner, string objectId, string name, string? icon, string domain = "switch")
        : base(owner, domain, objectId, name) => _icon = icon;

    /// <summary>Turns it on (as an action).</summary>
    public CommandCall TurnOn() => Call("TurnOn");

    /// <summary>Turns it off (as an action).</summary>
    public CommandCall TurnOff() => Call("TurnOff");

    /// <summary>Toggles it (as an action).</summary>
    public CommandCall Toggle() => Call("Toggle");

    /// <summary>Turns it on.</summary>
    /// <param name="cancellationToken">Cancels publishing.</param>
    public Task TurnOnAsync(CancellationToken cancellationToken = default) => TurnOn().ExecuteAsync(cancellationToken);

    /// <summary>Turns it off.</summary>
    /// <param name="cancellationToken">Cancels publishing.</param>
    public Task TurnOffAsync(CancellationToken cancellationToken = default) => TurnOff().ExecuteAsync(cancellationToken);

    /// <summary>Toggles it.</summary>
    /// <param name="cancellationToken">Cancels publishing.</param>
    public Task ToggleAsync(CancellationToken cancellationToken = default) => Toggle().ExecuteAsync(cancellationToken);

    internal override void Configure(Dictionary<string, object?> config)
    {
        base.Configure(config);
        config["icon"] = _icon;
    }
}
