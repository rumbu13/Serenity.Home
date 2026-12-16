using System.Text.Json;
using HomeAssistant.Client.Models;
using HomeAssistant.Client.Models.Services;
using Serenity.Discovery;

namespace Serenity.Providers.HomeAssistant;

/// <summary>
/// Maps HA services to commands. A service that targets entities of a domain becomes a command on each
/// such entity that supports it; any other service becomes a command on the HA instance Thing.
/// </summary>
internal sealed class HAServiceCommands(IReadOnlyDictionary<string, IReadOnlyDictionary<string, HAService>> services)
{
    public IReadOnlyList<CommandInfo> ForEntity(string domain, HAEntityState state, string? integration)
    {
        long features = SupportedFeatures(state);
        string? deviceClass = state.Attributes is not null
            && state.Attributes.TryGetValue("device_class", out JsonElement dc)
            && dc.ValueKind == JsonValueKind.String
                ? dc.GetString()
                : null;

        List<CommandInfo> commands = [];
        foreach ((string serviceDomain, string name, HAService service) in All())
        {
            // Only domain-targeted services live on entities; "any entity" services go to the instance.
            if (service.Target?.Entity is { } filters
                && filters.Any(f => f.Domain.Count > 0 && f.Matches(domain, deviceClass, integration, features)))
            {
                commands.Add(Command(HAStateTypes.Pascal(name), serviceDomain, name, service, features));
            }
        }

        return commands;
    }

    public IReadOnlyList<CommandInfo> ForInstance()
    {
        List<CommandInfo> commands = [];
        foreach ((string serviceDomain, string name, HAService service) in All())
        {
            if (service.Target?.Entity is { Count: > 0 } filters && filters.All(f => f.Domain.Count > 0))
            {
                continue; // domain-targeted: lives on the entities
            }

            CommandInfo command = Command(HAStateTypes.Pascal($"{serviceDomain}_{name}"), serviceDomain, name, service, features: null);

            // Services that target any entity (homeassistant.turn_on, ...) take the entity ids explicitly.
            commands.Add(service.Target is null
                ? command
                : command with
                {
                    Parameters = [new NamedValue("EntityId", new ValueInfo.List(ValueInfo.Of<string>())), .. command.Parameters],
                    Hints = new Dictionary<string, string>(command.Hints) { [FieldsHint] = string.Join(",", ["entity_id", .. command.Hints[FieldsHint].Split(',', StringSplitOptions.RemoveEmptyEntries)]) },
                });
        }

        return commands;
    }

    private IEnumerable<(string Domain, string Name, HAService Service)> All() =>
        services.SelectMany(d => d.Value.Select(s => (d.Key, s.Key, s.Value)));

    /// <summary>The hint with the HA service name, e.g. <c>light.turn_on</c>.</summary>
    public const string ServiceHint = "service";

    /// <summary>The hint with the HA field names of the parameters, in parameter order, comma-separated.</summary>
    public const string FieldsHint = "fields";

    private static CommandInfo Command(string commandName, string serviceDomain, string service, HAService definition, long? features)
    {
        List<NamedValue> parameters = [];
        List<string> fields = [];
        foreach ((string fieldName, HAField field) in Flatten(definition.Fields))
        {
            if (field.Selector is not { } selector || !Applies(field.Filter, features))
            {
                continue;
            }

            ValueInfo type = HASelectors.ToValueInfo(selector, $"{serviceDomain}_{service}_{fieldName}");
            parameters.Add(new NamedValue(HAStateTypes.Pascal(fieldName), field.Required ? type : new ValueInfo.Nullable(type)));
            fields.Add(fieldName);
        }

        return new CommandInfo(commandName, parameters)
        {
            Hints = new Dictionary<string, string> { [ServiceHint] = $"{serviceDomain}.{service}", [FieldsHint] = string.Join(",", fields) },
        };
    }

    // Sections (e.g. "advanced_fields") only group fields in the UI; their fields are parameters like any other.
    private static IEnumerable<KeyValuePair<string, HAField>> Flatten(IReadOnlyDictionary<string, HAField>? fields) =>
        fields?.SelectMany(f => f.Value.IsSection ? Flatten(f.Value.Fields) : [f]) ?? [];

    // A field filtered by supported features applies only when the entity supports all bits of one of them.
    // On the instance (no entity) every field applies.
    private static bool Applies(HAFieldFilter? filter, long? features) =>
        features is null
        || filter is not { SupportedFeatures.Count: > 0 }
        || filter.SupportedFeatures.Any(bits => (features & bits) == bits);

    private static long SupportedFeatures(HAEntityState state) =>
        state.Attributes is not null && state.Attributes.TryGetValue("supported_features", out JsonElement value) && value.TryGetInt64(out long bits)
            ? bits
            : 0;
}
