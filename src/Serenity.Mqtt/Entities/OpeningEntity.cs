using System.Globalization;
using Serenity.Runtime;
using Serenity.Things;

namespace Serenity.Mqtt;

/// <summary>Base for covers and valves: open, close, stop, and a position in percent (0 closed, 100 open).</summary>
public abstract class OpeningEntity : MqttEntity
{
    private protected OpeningEntity(MqttEntities owner, string domain, string objectId, string name)
        : base(owner, domain, objectId, name)
    {
    }

    /// <summary>Open, closed, or moving.</summary>
    public ThingProperty<OpeningState> State => GetProperty<OpeningState>("State");

    /// <summary>The position in percent, 0 closed and 100 open.</summary>
    public ThingProperty<int?> Position => GetProperty<int?>("Position");

    /// <summary>Opens it (as an action).</summary>
    public CommandCall Open() => Call("Open");

    /// <summary>Closes it (as an action).</summary>
    public CommandCall Close() => Call("Close");

    /// <summary>Stops it (as an action).</summary>
    public CommandCall Stop() => Call("Stop");

    /// <summary>Moves it to a position (as an action).</summary>
    /// <param name="position">0 closed, 100 open.</param>
    public CommandCall SetPosition(int position) => Call("SetPosition", position);

    /// <summary>Opens it.</summary>
    /// <param name="cancellationToken">Cancels publishing.</param>
    public Task OpenAsync(CancellationToken cancellationToken = default) => Open().ExecuteAsync(cancellationToken);

    /// <summary>Closes it.</summary>
    /// <param name="cancellationToken">Cancels publishing.</param>
    public Task CloseAsync(CancellationToken cancellationToken = default) => Close().ExecuteAsync(cancellationToken);

    /// <summary>Stops it.</summary>
    /// <param name="cancellationToken">Cancels publishing.</param>
    public Task StopAsync(CancellationToken cancellationToken = default) => Stop().ExecuteAsync(cancellationToken);

    /// <summary>Moves it to a position.</summary>
    /// <param name="position">0 closed, 100 open.</param>
    /// <param name="cancellationToken">Cancels publishing.</param>
    public Task SetPositionAsync(int position, CancellationToken cancellationToken = default) => SetPosition(position).ExecuteAsync(cancellationToken);

    /// <summary>Reports where it really is, when your code knows (a motor that finished moving).</summary>
    /// <param name="state">The state.</param>
    /// <param name="position">The position, when known.</param>
    /// <param name="cancellationToken">Cancels publishing.</param>
    public Task ReportAsync(OpeningState state, int? position = null, CancellationToken cancellationToken = default) =>
        PublishStateAsync(state, position, cancellationToken);

    internal override void Configure(Dictionary<string, object?> config)
    {
        config["state_topic"] = "~/state";
        config["command_topic"] = "~/set";
        config["position_topic"] = "~/position";
        config["set_position_topic"] = "~/position/set";
    }

    internal override Task OnMessageAsync(string topic, string payload) => topic switch
    {
        "set" => Command(payload, CancellationToken.None),
        "position/set" when int.TryParse(payload, NumberStyles.Integer, CultureInfo.InvariantCulture, out int p) => MoveAsync(p, CancellationToken.None),
        "state" when Parse(payload) is { } state => Restored(Values.Of("State", ValueConverter.ToNeutral(state))),
        "position" when int.TryParse(payload, NumberStyles.Integer, CultureInfo.InvariantCulture, out int p) => Restored(Values.Of("Position", p)),
        _ => Task.CompletedTask,
    };

    internal override Task ExecuteAsync(string command, IReadOnlyList<object?> arguments, CancellationToken cancellationToken) => command switch
    {
        "Open" => Command("OPEN", cancellationToken),
        "Close" => Command("CLOSE", cancellationToken),
        "Stop" => Command("STOP", cancellationToken),
        "SetPosition" => MoveAsync(Convert.ToInt32(arguments[0], CultureInfo.InvariantCulture), cancellationToken),
        _ => throw Unknown(command),
    };

    internal override Task ApplyDefaultAsync(CancellationToken cancellationToken) =>
        Has("State") ? Task.CompletedTask : PublishStateAsync(OpeningState.Closed, 0, cancellationToken);

    internal override async Task PublishCurrentAsync(CancellationToken cancellationToken)
    {
        if (Current("State") is { Status: ValueStatus.Available, Value: string state })
        {
            await PublishAsync("state", state, cancellationToken).ConfigureAwait(false);
        }

        if (Current("Position") is { Status: ValueStatus.Available, Value: int position })
        {
            await PublishAsync("position", position.ToString(CultureInfo.InvariantCulture), cancellationToken).ConfigureAwait(false);
        }
    }

    private Task Command(string payload, CancellationToken cancellationToken) => payload switch
    {
        "OPEN" => PublishStateAsync(OpeningState.Open, 100, cancellationToken),
        "CLOSE" => PublishStateAsync(OpeningState.Closed, 0, cancellationToken),
        "STOP" => PublishStateAsync(OpeningState.Stopped, null, cancellationToken),
        _ => Task.CompletedTask,
    };

    private Task MoveAsync(int position, CancellationToken cancellationToken)
    {
        position = Math.Clamp(position, 0, 100);
        return PublishStateAsync(position == 0 ? OpeningState.Closed : OpeningState.Open, position, cancellationToken);
    }

    private async Task PublishStateAsync(OpeningState state, int? position, CancellationToken cancellationToken)
    {
        string source = (string)ValueConverter.ToNeutral(state)!;
        await PublishAsync("state", source, cancellationToken).ConfigureAwait(false);
        Report(Values.Of("State", source));
        if (position is { } p)
        {
            await PublishAsync("position", p.ToString(CultureInfo.InvariantCulture), cancellationToken).ConfigureAwait(false);
            Report(Values.Of("Position", p));
        }
    }

    private static OpeningState? Parse(string payload)
    {
        try
        {
            return ValueConverter.To<OpeningState?>(payload);
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private Task Restored(KeyValuePair<string, ThingValue> value)
    {
        Report(value);
        return Task.CompletedTask;
    }
}
