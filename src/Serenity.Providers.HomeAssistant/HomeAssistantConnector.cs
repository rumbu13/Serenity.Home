using System.Text.Json;
using HomeAssistant.Client;
using HomeAssistant.Client.Models;
using HomeAssistant.Client.Models.Services;
using Microsoft.Extensions.Logging;
using Serenity.Discovery;
using Serenity.Runtime;

namespace Serenity.Providers.HomeAssistant;

/// <summary>
/// Keeps HA Things current: runs discovery to learn the shape (the same mapping as the generated code), loads all
/// states, then follows <c>state_changed</c>. Commands become service calls. The client reconnects by itself; while
/// it is down every HA Thing is unavailable, and states are reloaded when it is back.
/// </summary>
public sealed partial class HomeAssistantConnector(IHAClient client, ILogger<HomeAssistantConnector> logger) : IConnector
{
    private const string AttributeHint = "attribute";
    private const string IdPrefix = "ha:";

    private Shape? _shape;

    /// <inheritdoc/>
    public string Provider => "HomeAssistant";

    /// <inheritdoc/>
    public bool Owns(string thingId) => thingId.StartsWith(IdPrefix, StringComparison.Ordinal);

    /// <inheritdoc/>
    public async Task RunAsync(IThingSink sink, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(sink);

        await client.ConnectAsync(cancellationToken).ConfigureAwait(false);
        _shape = new Shape(await new HomeAssistantProvider(client).DiscoverAsync(cancellationToken).ConfigureAwait(false));
        LogShape(logger, _shape.Things.Count);

        void OnConnectionStateChanged(object? sender, HAConnectionStateChangedEventArgs e)
        {
            if (e.State == HAConnectionState.Disconnected)
            {
                sink.SetAllUnavailable();
            }
            else if (e.State == HAConnectionState.Connected && e.IsReconnect)
            {
                _ = Task.Run(() => LoadStatesQuietlyAsync(sink, cancellationToken), CancellationToken.None);
            }
        }

        // Subscribe before loading, so no change between the two is lost (the store ignores repeats).
        await using IHASubscription<HAStateChangedEvent> changes = client.SubscribeStateChanges(cancellationToken);
        client.ConnectionStateChanged += OnConnectionStateChanged;
        try
        {
            await LoadStatesAsync(sink, cancellationToken).ConfigureAwait(false);
            sink.Ready();
            await foreach (HAStateChangedEvent change in changes.WithCancellation(cancellationToken).ConfigureAwait(false))
            {
                Apply(sink, change.EntityId, change.NewState, change.OldState);
            }
        }
        finally
        {
            client.ConnectionStateChanged -= OnConnectionStateChanged;
        }
    }

    /// <inheritdoc/>
    public async Task ExecuteAsync(string thingId, string command, IReadOnlyList<object?> arguments, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        Shape shape = _shape ?? throw new InvalidOperationException("Home Assistant is not connected yet.");
        if (!shape.Commands.TryGetValue((thingId, command), out CommandInfo? info))
        {
            throw new InvalidOperationException($"{thingId} has no command {command} in Home Assistant (anymore); run Discover again.");
        }

        string service = info.Hints[HAServiceCommands.ServiceHint];
        string[] fields = info.Hints.TryGetValue(HAServiceCommands.FieldsHint, out string? f) ? f.Split(',', StringSplitOptions.RemoveEmptyEntries) : [];

        Dictionary<string, object?> data = new(StringComparer.Ordinal);
        for (int i = 0; i < arguments.Count && i < fields.Length; i++)
        {
            if (arguments[i] is { } argument)
            {
                data[fields[i]] = HAStateValues.ToServiceData(argument);
            }
        }

        int dot = service.IndexOf('.', StringComparison.Ordinal);
        HAServiceTarget? target = thingId == HAIds.Instance ? null : HAServiceTarget.Entities(thingId[IdPrefix.Length..]);
        await client.CallServiceAsync(service[..dot], service[(dot + 1)..], data.Count > 0 ? data : null, target, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task LoadStatesAsync(IThingSink sink, CancellationToken cancellationToken)
    {
        IReadOnlyList<HAEntityState> states = await client.GetStatesAsync(cancellationToken).ConfigureAwait(false);
        foreach (HAEntityState state in states)
        {
            Apply(sink, state.EntityId, state, oldState: null);
        }

        LogStatesLoaded(logger, states.Count);
    }

    private async Task LoadStatesQuietlyAsync(IThingSink sink, CancellationToken cancellationToken)
    {
        try
        {
            await LoadStatesAsync(sink, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogReloadFailed(logger, ex);
        }
    }

    private void Apply(IThingSink sink, string entityId, HAEntityState? state, HAEntityState? oldState)
    {
        string thingId = HAIds.Entity(entityId);
        if (_shape is not { } shape || !shape.Things.TryGetValue(thingId, out ThingInfo? info))
        {
            return; // not in the model (new since the last discovery, or disabled)
        }

        if (state is null || state.State == "unavailable")
        {
            sink.Report(thingId, info.Properties.Select(p => KeyValuePair.Create(p.Name, ThingValue.Unavailable)));
            return;
        }

        sink.Report(thingId, info.Properties.Select(p => KeyValuePair.Create(p.Name, Value(p, state))));

        // Event entities: a new state (the time it fired) is the event; its type is in the attributes.
        if (oldState is not null
            && info.Events.Any(e => e.Name == "Fired")
            && state.State != oldState.State
            && state.State is not ("unknown" or "unavailable"))
        {
            sink.Raise(thingId, "Fired", Attribute(state, "event_type") is { ValueKind: JsonValueKind.String } type ? type.GetString() : null);
        }
    }

    private static ThingValue Value(PropertyInfo property, HAEntityState state) =>
        property.Hints.TryGetValue(AttributeHint, out string? attribute)
            ? ThingValue.Of(Attribute(state, attribute) is { ValueKind: not JsonValueKind.Null } value ? value : null)
            : HAStateValues.Convert(state.State, property.Type);

    private static JsonElement? Attribute(HAEntityState state, string name) =>
        state.Attributes is not null && state.Attributes.TryGetValue(name, out JsonElement value) ? value : null;

    [LoggerMessage(Level = LogLevel.Information, Message = "Home Assistant: {Count} Things discovered")]
    private static partial void LogShape(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Information, Message = "Home Assistant: {Count} states loaded")]
    private static partial void LogStatesLoaded(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Home Assistant: reloading states after reconnect failed")]
    private static partial void LogReloadFailed(ILogger logger, Exception exception);

    /// <summary>What discovery found: Things by id and commands by (Thing id, command).</summary>
    private sealed class Shape(IReadOnlyList<ThingInfo> things)
    {
        public Dictionary<string, ThingInfo> Things { get; } = things.ToDictionary(t => t.Id, StringComparer.Ordinal);

        public Dictionary<(string ThingId, string Command), CommandInfo> Commands { get; } =
            things.SelectMany(t => t.Commands.Select(c => KeyValuePair.Create((t.Id, c.Name), c))).ToDictionary();
    }
}
