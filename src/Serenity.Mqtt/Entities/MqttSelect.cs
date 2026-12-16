using Serenity.Runtime;
using Serenity.Things;

namespace Serenity.Mqtt;

/// <summary>A choice you make in HA (a house mode: Home, Away, Night); the last choice survives restarts.</summary>
public sealed class MqttSelect : MqttEntity
{
    private readonly IReadOnlyList<string> _options;

    internal MqttSelect(MqttEntities owner, string objectId, string name, IReadOnlyList<string> options)
        : base(owner, "select", objectId, name) =>
        _options = options is { Count: > 0 } ? options : throw new ArgumentException("A select needs options.", nameof(options));

    /// <summary>The chosen option.</summary>
    public ThingProperty<string> State => GetProperty<string>("State");

    /// <summary>The options.</summary>
    public IReadOnlyList<string> Options => _options;

    /// <summary>Chooses an option (as an action).</summary>
    /// <param name="option">One of <see cref="Options"/>.</param>
    public CommandCall Select(string option) => Call("Select", option);

    /// <summary>Chooses an option.</summary>
    /// <param name="option">One of <see cref="Options"/>.</param>
    /// <param name="cancellationToken">Cancels publishing.</param>
    public Task SelectAsync(string option, CancellationToken cancellationToken = default) => Select(option).ExecuteAsync(cancellationToken);

    internal override void Configure(Dictionary<string, object?> config)
    {
        config["state_topic"] = "~/state";
        config["command_topic"] = "~/set";
        config["options"] = _options;
    }

    internal override Task OnMessageAsync(string topic, string payload) => topic switch
    {
        "state" when _options.Contains(payload) => Restored(payload),
        "set" when _options.Contains(payload) => SelectOptionAsync(payload, CancellationToken.None),
        _ => Task.CompletedTask,
    };

    internal override Task ExecuteAsync(string command, IReadOnlyList<object?> arguments, CancellationToken cancellationToken) =>
        command == "Select" && arguments[0] is string option && _options.Contains(option)
            ? SelectOptionAsync(option, cancellationToken)
            : throw new ArgumentException($"'{Argument(arguments)}' is not one of {string.Join(", ", _options)}.");

    internal override Task ApplyDefaultAsync(CancellationToken cancellationToken) =>
        Has("State") ? Task.CompletedTask : SelectOptionAsync(_options[0], cancellationToken);

    internal override Task PublishCurrentAsync(CancellationToken cancellationToken) =>
        Current("State") is { Status: ValueStatus.Available, Value: string v } ? PublishAsync("state", v, cancellationToken) : Task.CompletedTask;

    private static object? Argument(IReadOnlyList<object?> arguments) => arguments.Count > 0 ? arguments[0] : null;

    private async Task SelectOptionAsync(string option, CancellationToken cancellationToken)
    {
        await PublishAsync("state", option, cancellationToken).ConfigureAwait(false);
        Report(Values.Of("State", option));
    }

    private Task Restored(string option)
    {
        Report(Values.Of("State", option));
        return Task.CompletedTask;
    }
}
