using System.Globalization;
using Serenity.Runtime;
using Serenity.Things;

namespace Serenity.Mqtt;

/// <summary>Base for on/off entities with a level in percent: a light's brightness, a fan's speed.</summary>
public abstract class LevelEntity : OnOffEntity
{
    private readonly string _level;
    private readonly string _stateKey;
    private readonly string _commandKey;

    private protected LevelEntity(MqttEntities owner, string domain, string objectId, string name, string level, string stateKey, string commandKey)
        : base(owner, domain, objectId, name) => (_level, _stateKey, _commandKey) = (level, stateKey, commandKey);

    private protected string LevelTopic => _level.ToLowerInvariant();

    private protected ThingProperty<int?> LevelProperty => GetProperty<int?>(_level);

    internal override void Configure(Dictionary<string, object?> config)
    {
        base.Configure(config);
        config[_stateKey] = $"~/{LevelTopic}";
        config[_commandKey] = $"~/{LevelTopic}/set";
    }

    internal override Task OnMessageAsync(string topic, string payload)
    {
        if (topic == LevelTopic && int.TryParse(payload, NumberStyles.Integer, CultureInfo.InvariantCulture, out int restored))
        {
            Report(Values.Of(_level, restored));
            return Task.CompletedTask;
        }

        return topic == $"{LevelTopic}/set" && int.TryParse(payload, NumberStyles.Integer, CultureInfo.InvariantCulture, out int level)
            ? SetLevelAsync(level, CancellationToken.None)
            : base.OnMessageAsync(topic, payload);
    }

    internal override Task ExecuteAsync(string command, IReadOnlyList<object?> arguments, CancellationToken cancellationToken) => command switch
    {
        "TurnOn" when arguments.Count > 0 && arguments[0] is { } level => SetLevelAsync(Convert.ToInt32(level, CultureInfo.InvariantCulture), cancellationToken),
        "SetLevel" => SetLevelAsync(Convert.ToInt32(arguments[0], CultureInfo.InvariantCulture), cancellationToken),
        _ => base.ExecuteAsync(command, arguments, cancellationToken),
    };

    internal override async Task PublishCurrentAsync(CancellationToken cancellationToken)
    {
        await base.PublishCurrentAsync(cancellationToken).ConfigureAwait(false);
        if (Current(_level) is { Status: ValueStatus.Available, Value: int level })
        {
            await PublishAsync(LevelTopic, level.ToString(CultureInfo.InvariantCulture), cancellationToken).ConfigureAwait(false);
        }
    }

    // A level above 0 turns it on; 0 turns it off.
    private async Task SetLevelAsync(int level, CancellationToken cancellationToken)
    {
        level = Math.Clamp(level, 0, 100);
        await PublishAsync(LevelTopic, level.ToString(CultureInfo.InvariantCulture), cancellationToken).ConfigureAwait(false);
        Report(Values.Of(_level, level));
        await SetStateAsync(level > 0, cancellationToken).ConfigureAwait(false);
    }
}
