using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MQTTnet;
using MQTTnet.Formatter;
using MQTTnet.Protocol;
using Serenity.Runtime;

namespace Serenity.Mqtt;

/// <summary>
/// Publishes Serenity's MQTT entities to Home Assistant: discovery configs and states (retained), availability with a
/// last will (HA shows them unavailable when Serenity stops), and HA's commands back to the entities. Reconnects by
/// being restarted by the runtime; every entity is published again on each connection.
/// </summary>
public sealed partial class MqttConnector(IOptions<MqttOptions> options, ILogger<MqttConnector> logger) : IConnector
{
    private readonly MqttOptions _options = options.Value;
    private readonly ConcurrentDictionary<string, MqttEntity> _entities = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, List<KeyValuePair<string, ThingValue>>> _values = new(StringComparer.Ordinal);
    private IMqttClient? _client;
    private IThingSink? _sink;

    /// <inheritdoc/>
    public string Provider => "Mqtt";

    internal MqttOptions Options => _options;

    internal string AvailabilityTopic => $"{_options.BaseTopic}/status";

    /// <inheritdoc/>
    public bool Owns(string thingId) => thingId.StartsWith("mqtt:", StringComparison.Ordinal);

    /// <inheritdoc/>
    public async Task RunAsync(IThingSink sink, CancellationToken cancellationToken)
    {
        _sink = sink;
        IMqttClient client = new MqttClientFactory().CreateMqttClient();
        TaskCompletionSource disconnected = new(TaskCreationOptions.RunContinuationsAsynchronously);
        client.DisconnectedAsync += e =>
        {
            disconnected.TrySetResult();
            return Task.CompletedTask;
        };
        client.ApplicationMessageReceivedAsync += OnMessageAsync;

        MqttClientOptionsBuilder builder = new MqttClientOptionsBuilder()
            .WithTcpServer(_options.Host, _options.Port)
            .WithClientId(_options.ClientId)
            .WithProtocolVersion(MqttProtocolVersion.V311) // what HA uses; every broker speaks it
            .WithTimeout(TimeSpan.FromSeconds(10))
            .WithCleanSession()
            .WithKeepAlivePeriod(TimeSpan.FromSeconds(30))
            .WithWillTopic(AvailabilityTopic)
            .WithWillPayload("offline")
            .WithWillRetain();
        if (!string.IsNullOrEmpty(_options.Username))
        {
            builder = builder.WithCredentials(_options.Username, _options.Password);
        }

        try
        {
            await client.ConnectAsync(builder.Build(), cancellationToken).ConfigureAwait(false);
            _client = client;
            LogConnected(logger, _options.Host, _options.Port);

            await PublishAsync(AvailabilityTopic, "online", retain: true, cancellationToken).ConfigureAwait(false);
            foreach (MqttEntity entity in _entities.Values)
            {
                await AnnounceAsync(entity, cancellationToken).ConfigureAwait(false);
            }

            sink.Ready();
            await disconnected.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
            throw new InvalidOperationException("The MQTT broker closed the connection.");
        }
        finally
        {
            if (client.IsConnected)
            {
                // A clean disconnect doesn't trigger the last will: say offline, so HA marks the entities unavailable.
                await PublishAsync(AvailabilityTopic, "offline", retain: true, CancellationToken.None).ConfigureAwait(false);
                _client = null;
                await client.DisconnectAsync(cancellationToken: CancellationToken.None).ConfigureAwait(false);
            }

            _client = null;

            client.Dispose();
        }
    }

    /// <inheritdoc/>
    public Task ExecuteAsync(string thingId, string command, IReadOnlyList<object?> arguments, CancellationToken cancellationToken) =>
        _entities.TryGetValue(thingId, out MqttEntity? entity)
            ? entity.ExecuteAsync(command, arguments, cancellationToken)
            : throw new InvalidOperationException($"{thingId} is not an MQTT entity of this Serenity.");

    internal async Task AddAsync(MqttEntity entity)
    {
        if (!_entities.TryAdd(entity.Id, entity))
        {
            throw new InvalidOperationException($"An MQTT entity {entity.Domain}.{entity.ObjectId} already exists.");
        }

        if (_client is { IsConnected: true })
        {
            await AnnounceAsync(entity, CancellationToken.None).ConfigureAwait(false);
        }
    }

    internal void Report(string thingId, IEnumerable<KeyValuePair<string, ThingValue>> values)
    {
        List<KeyValuePair<string, ThingValue>> list = [.. values];
        _values.AddOrUpdate(thingId, list, (_, old) => [.. old.Where(o => list.All(n => n.Key != o.Key)), .. list]);
        _sink?.Report(thingId, list);
    }

    internal void Raise(string thingId, string eventName, object? payload = null) => _sink?.Raise(thingId, eventName, payload);

    internal async Task PublishAsync(string topic, string payload, bool retain, CancellationToken cancellationToken)
    {
        IMqttClient client = _client is { IsConnected: true } c ? c : throw new InvalidOperationException("Not connected to the MQTT broker.");
        MqttApplicationMessage message = new MqttApplicationMessageBuilder()
            .WithTopic(topic)
            .WithPayload(payload)
            .WithRetainFlag(retain)
            .WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtLeastOnce)
            .Build();
        await client.PublishAsync(message, cancellationToken).ConfigureAwait(false);
    }

    // The discovery config, then the entity's own values (so HA has a state right away, also after a reconnect).
    private async Task AnnounceAsync(MqttEntity entity, CancellationToken cancellationToken)
    {
        Dictionary<string, object?> config = new(StringComparer.Ordinal)
        {
            ["name"] = entity.Name,
            ["unique_id"] = $"serenity_{entity.Domain}_{entity.ObjectId}",
            ["default_entity_id"] = $"{entity.Domain}.{entity.ObjectId}",
            ["object_id"] = entity.ObjectId,
            ["~"] = entity.BaseTopic,
            ["availability_topic"] = AvailabilityTopic,
            ["device"] = new Dictionary<string, object>
            {
                ["identifiers"] = new[] { _options.ClientId },
                ["name"] = _options.DeviceName,
                ["manufacturer"] = "Serenity",
                ["model"] = "House model",
            },
        };
        entity.Configure(config);
        foreach (string empty in config.Where(c => c.Value is null).Select(c => c.Key).ToList())
        {
            config.Remove(empty); // HA rejects a config with null values
        }

        string topic = $"{_options.DiscoveryPrefix}/{entity.Domain}/{_options.ClientId}_{entity.ObjectId}/config";
        await PublishAsync(topic, JsonSerializer.Serialize(config), retain: true, cancellationToken).ConfigureAwait(false);

        // Subscribing per entity, once it exists, makes the broker send its saved (retained) values to it now.
        IMqttClient client = _client ?? throw new InvalidOperationException("Not connected to the MQTT broker.");
        await client.SubscribeAsync($"{entity.BaseTopic}/#", MqttQualityOfServiceLevel.AtLeastOnce, cancellationToken).ConfigureAwait(false);
        await entity.PublishCurrentAsync(cancellationToken).ConfigureAwait(false);
        if (_values.TryGetValue(entity.Id, out List<KeyValuePair<string, ThingValue>>? values))
        {
            _sink?.Report(entity.Id, values);
        }

        // A value saved on the broker (retained) comes back within moments of subscribing; without one, a new entity
        // starts from its default (a switch off, a number at its minimum), so the first change from HA is a transition.
        _ = Task.Run(async () =>
        {
            await Task.Delay(TimeSpan.FromSeconds(2), CancellationToken.None).ConfigureAwait(false);
            try
            {
                await entity.ApplyDefaultAsync(CancellationToken.None).ConfigureAwait(false);
            }
            catch (InvalidOperationException)
            {
                // disconnected meanwhile: the next connection announces it again
            }
        }, CancellationToken.None);
    }

    private async Task OnMessageAsync(MqttApplicationMessageReceivedEventArgs e)
    {
        // serenity/<domain>/<object>/<rest...>
        string[] parts = e.ApplicationMessage.Topic.Split('/', 4);
        if (parts.Length < 4 || parts[0] != _options.BaseTopic || !_entities.TryGetValue($"mqtt:{parts[1]}.{parts[2]}", out MqttEntity? entity))
        {
            return;
        }

        try
        {
            await entity.OnMessageAsync(parts[3], e.ApplicationMessage.ConvertPayloadToString() ?? string.Empty).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            LogMessageFailed(logger, e.ApplicationMessage.Topic, ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "MQTT: connected to {Host}:{Port}")]
    private static partial void LogConnected(ILogger logger, string host, int port);

    [LoggerMessage(Level = LogLevel.Warning, Message = "MQTT: handling a message on {Topic} failed")]
    private static partial void LogMessageFailed(ILogger logger, string topic, Exception exception);
}
