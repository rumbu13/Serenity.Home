using System.Text.Json;
using HomeAssistant.Client;
using Serenity.Discovery;

namespace Serenity.Providers.HomeAssistant;

/// <summary>
/// Maps HA services to commands. A service that targets entities of a domain becomes a command on each
/// such entity that supports it; any other service becomes a command on the HA instance Thing.
/// </summary>
internal sealed class HAServiceCommands(IReadOnlyDictionary<string, IReadOnlyDictionary<string, HAService>> services)
{
    public IReadOnlyList<CommandInfo> ForEntity(string domain, HAEntityState state)
    {
        long features = SupportedFeatures(state);
        string? deviceClass = state.Attributes is not null && state.Attributes.TryGetValue("device_class", out JsonElement dc)
            ? dc.GetString()
            : null;

        List<CommandInfo> commands = [];
        foreach ((string serviceDomain, IReadOnlyDictionary<string, HAService> domainServices) in services)
        {
            foreach ((string name, HAService service) in domainServices)
            {
                if (EntityFilters(service) is { Count: > 0 } filters
                    && filters.Any(f => f.Matches(domain, deviceClass, features)))
                {
                    commands.Add(Command(HAStateTypes.Pascal(name), serviceDomain, name, service, features));
                }
            }
        }

        return commands;
    }

    public IReadOnlyList<CommandInfo> ForInstance()
    {
        List<CommandInfo> commands = [];
        foreach ((string serviceDomain, IReadOnlyDictionary<string, HAService> domainServices) in services)
        {
            foreach ((string name, HAService service) in domainServices)
            {
                IReadOnlyList<EntityFilter>? filters = EntityFilters(service);
                if (filters is { Count: > 0 } && filters.All(f => f.Domains.Count > 0))
                {
                    continue; // domain-targeted: lives on the entities
                }

                CommandInfo command = Command(HAStateTypes.Pascal($"{serviceDomain}_{name}"), serviceDomain, name, service, features: null);

                // Services that target any entity (homeassistant.turn_on, ...) take the entity ids explicitly.
                commands.Add(service.Target is null
                    ? command
                    : command with { Parameters = [new NamedValue("EntityId", new ValueInfo.List(ValueInfo.Of<string>())), .. command.Parameters] });
            }
        }

        return commands;
    }

    private static CommandInfo Command(string commandName, string serviceDomain, string service, HAService definition, long? features)
    {
        List<NamedValue> parameters = [];
        foreach ((string fieldName, HAField field) in Flatten(definition.Fields))
        {
            // Fields filtered out by supported features don't apply to this entity.
            if (field.Selector is not { ValueKind: JsonValueKind.Object } selector || !FieldApplies(field, features))
            {
                continue;
            }

            ValueInfo type = HASelectors.ToValueInfo(selector, $"{serviceDomain}_{service}_{fieldName}");
            parameters.Add(new NamedValue(HAStateTypes.Pascal(fieldName), field.Required ? type : new ValueInfo.Nullable(type)));
        }

        return new CommandInfo(commandName, parameters)
        {
            Hints = new Dictionary<string, string> { ["service"] = $"{serviceDomain}.{service}" },
        };
    }

    // Sections (e.g. "advanced_fields") only group fields in the UI; their fields are parameters like any other.
    private static IEnumerable<KeyValuePair<string, HAField>> Flatten(IReadOnlyDictionary<string, HAField>? fields) =>
        fields?.SelectMany(f => f.Value.IsSection ? Flatten(f.Value.Fields) : [f]) ?? [];

    private static bool FieldApplies(HAField field, long? features)
    {
        if (features is null
            || field.Filter is not { ValueKind: JsonValueKind.Object } filter
            || !filter.TryGetProperty("supported_features", out JsonElement required))
        {
            return true;
        }

        return required.EnumerateArray().Any(f => f.TryGetInt64(out long bits) && (features & bits) == bits);
    }

    private static long SupportedFeatures(HAEntityState state) =>
        state.Attributes is not null && state.Attributes.TryGetValue("supported_features", out JsonElement value) && value.TryGetInt64(out long bits)
            ? bits
            : 0;

    /// <summary>The service's entity target filters; null when the service has no entity target.</summary>
    private static List<EntityFilter>? EntityFilters(HAService service)
    {
        if (service.Target?.Entity is not { } entity)
        {
            return null;
        }

        // Newer HA versions send a list of filters, older ones a single object.
        IEnumerable<JsonElement> items = entity.ValueKind switch
        {
            JsonValueKind.Array => entity.EnumerateArray(),
            JsonValueKind.Object => [entity],
            _ => [],
        };

        return [.. items.Select(EntityFilter.Parse)];
    }

    private sealed record EntityFilter(IReadOnlyList<string> Domains, IReadOnlyList<string> DeviceClasses, IReadOnlyList<long> Features)
    {
        public static EntityFilter Parse(JsonElement filter) =>
            new(Strings(filter, "domain"), Strings(filter, "device_class"), Numbers(filter, "supported_features"));

        public bool Matches(string domain, string? deviceClass, long features) =>
            Domains.Contains(domain)
            && (DeviceClasses.Count == 0 || (deviceClass is not null && DeviceClasses.Contains(deviceClass)))
            && (Features.Count == 0 || Features.Any(bits => (features & bits) == bits));

        private static string[] Strings(JsonElement filter, string name) =>
            !filter.TryGetProperty(name, out JsonElement value) ? []
            : value.ValueKind == JsonValueKind.Array ? [.. value.EnumerateArray().Select(v => v.GetString() ?? string.Empty)]
            : [value.GetString() ?? string.Empty];

        private static long[] Numbers(JsonElement filter, string name) =>
            filter.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.Array
                ? [.. value.EnumerateArray().Where(v => v.ValueKind == JsonValueKind.Number).Select(v => v.GetInt64())]
                : [];
    }
}
