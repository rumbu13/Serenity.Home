using System.Globalization;
using Serenity.Discovery;

namespace Serenity.Discover.Generation;

/// <summary>
/// Builds one <see cref="SharedClass"/> per (provider, kind) as the union of the members of all its Things. A property,
/// parameter or event payload with different types across Things of one kind is an error: the provider must refine the kind.
/// </summary>
internal static class SharedClassBuilder
{
    // Members of Thing / object that generated members must not hide.
    private static readonly string[] s_reserved =
    [
        "Id", "Name", "Kind", "Labels", "Registry", "Definition", "GetProperty", "GetEvent", "Call", "Related",
        "ToString", "Equals", "GetHashCode", "GetType", "MemberwiseClone", "Finalize",
    ];

    public static Dictionary<(string Provider, string Kind), SharedClass> Build(
        IReadOnlyList<ModelNode> nodes,
        IReadOnlyDictionary<string, ProviderTypes> types,
        Diagnostics diagnostics)
    {
        Dictionary<(string, string), SharedClass> classes = [];
        Dictionary<string, string> classNames = new(StringComparer.Ordinal); // full name -> kind, for collisions

        foreach (IGrouping<(string Provider, string Kind), ModelNode> group in nodes
            .GroupBy(n => (n.Provider, n.Info.Kind))
            .OrderBy(g => g.Key.Provider, StringComparer.Ordinal)
            .ThenBy(g => g.Key.Kind, StringComparer.Ordinal))
        {
            ProviderTypes providerTypes = types[group.Key.Provider];
            string name = Naming.Pascal(group.Key.Kind);
            string fullName = $"global::{providerTypes.Namespace}.{name}";

            if (classNames.TryGetValue(fullName, out string? otherKind))
            {
                diagnostics.Error($"{group.Key.Provider}: kinds '{otherKind}' and '{group.Key.Kind}' both become class '{name}'.", [.. group.Select(n => n.Info.Id).Take(1)]);
                continue;
            }

            classNames[fullName] = group.Key.Kind;

            SharedClass shared = new(group.Key.Provider, group.Key.Kind, name, fullName) { ThingCount = group.Count() };
            shared.MemberNames.UnionWith(s_reserved);
            shared.MemberNames.Add(name);

            List<ThingInfo> things = [.. group.Select(n => n.Info)];
            AddProperties(shared, things, providerTypes, diagnostics);
            AddCommands(shared, things, providerTypes, diagnostics);
            AddEvents(shared, things, providerTypes, diagnostics);
            AddRelations(shared, things);

            classes[group.Key] = shared;
        }

        return classes;
    }

    private static void AddProperties(SharedClass shared, List<ThingInfo> things, ProviderTypes types, Diagnostics diagnostics)
    {
        foreach (IGrouping<string, (ThingInfo Thing, PropertyInfo Property)> property in things
            .SelectMany(t => t.Properties.Select(p => (Thing: t, Property: p)))
            .GroupBy(x => x.Property.Name, StringComparer.Ordinal))
        {
            string? type = SameType(
                property.Select(x => (x.Thing.Id, types.Render(x.Property.Type, x.Thing.Id, property.Key))),
                $"{shared.Provider} kind '{shared.Kind}', property '{property.Key}'",
                diagnostics);

            if (type is not null)
            {
                string memberName = Unique(shared, Naming.Pascal(property.Key), "Value");
                shared.Properties.Add(new PropertyMember(memberName, property.Key, type, FacetDoc([.. property.Select(x => x.Property.Type)])));
            }
        }
    }

    private static void AddCommands(SharedClass shared, List<ThingInfo> things, ProviderTypes types, Diagnostics diagnostics)
    {
        foreach (IGrouping<string, (ThingInfo Thing, CommandInfo Command)> command in things
            .SelectMany(t => t.Commands.Select(c => (Thing: t, Command: c)))
            .GroupBy(x => x.Command.Name, StringComparer.Ordinal))
        {
            int occurrences = command.Count();
            List<ParameterMember> parameters = [];

            // Union of parameters in first-seen order; required only when every Thing with this command requires it.
            foreach (IGrouping<string, (string ThingId, NamedValue Parameter)> parameter in command
                .SelectMany(x => x.Command.Parameters.Select(p => (ThingId: x.Thing.Id, Parameter: p)))
                .GroupBy(x => x.Parameter.Name, StringComparer.Ordinal))
            {
                string where = $"{shared.Provider} kind '{shared.Kind}', command '{command.Key}', parameter '{parameter.Key}'";
                string? type = SameType(
                    parameter.Select(x => (x.ThingId, types.Render(x.Parameter.Type, x.ThingId, $"{command.Key}({parameter.Key})"))),
                    where,
                    diagnostics);

                if (type is null)
                {
                    continue;
                }

                bool required = parameter.Count() == occurrences && parameter.All(x => x.Parameter.Type is not ValueInfo.Nullable);
                parameters.Add(new ParameterMember(Naming.Camel(Naming.Pascal(parameter.Key)), required ? type : ProviderTypes.Nullable(type), !required));
            }

            string memberName = Unique(shared, Naming.Pascal(command.Key), "Command");
            string asyncName = Unique(shared, memberName + "Async", "Command");
            shared.Commands.Add(new CommandMember(memberName, asyncName, command.Key, [.. parameters.Where(p => !p.Optional), .. parameters.Where(p => p.Optional)]));
        }
    }

    private static void AddEvents(SharedClass shared, List<ThingInfo> things, ProviderTypes types, Diagnostics diagnostics)
    {
        foreach (IGrouping<string, (ThingInfo Thing, EventInfo Event)> @event in things
            .SelectMany(t => t.Events.Select(e => (Thing: t, Event: e)))
            .GroupBy(x => x.Event.Name, StringComparer.Ordinal))
        {
            string? payload = SameType(
                @event.Select(x => (x.Thing.Id, x.Event.Payload is null ? "(none)" : types.Render(x.Event.Payload, x.Thing.Id, @event.Key))),
                $"{shared.Provider} kind '{shared.Kind}', event '{@event.Key}'",
                diagnostics);

            if (payload is not null)
            {
                string memberName = Unique(shared, Naming.Pascal(@event.Key), "Event");
                shared.Events.Add(new EventMember(memberName, @event.Key, payload == "(none)" ? null : payload));
            }
        }
    }

    // Relations that don't place a Thing in the tree (labels, tags, pools, ...) become navigable properties.
    private static void AddRelations(SharedClass shared, List<ThingInfo> things)
    {
        foreach (string relation in things
            .SelectMany(t => t.Relations.Select(r => r.Name))
            .Where(r => !GenerationRules.ContainmentRelations.Contains(r) && !GenerationRules.LabelRelations.Contains(r))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal))
        {
            shared.Relations.Add(new RelationMember(Unique(shared, Naming.Plural(Naming.Pascal(relation)), "Related"), relation));
        }
    }

    // All occurrences must render to the same C# type; otherwise report the first two that differ.
    private static string? SameType(IEnumerable<(string ThingId, string Type)> occurrences, string where, Diagnostics diagnostics)
    {
        (string ThingId, string Type)? first = null;
        foreach ((string thingId, string type) in occurrences)
        {
            if (first is null)
            {
                first = (thingId, type);
            }
            else if (type != first.Value.Type)
            {
                diagnostics.Error(
                    $"{where}: '{Short(first.Value.Type)}' on {first.Value.ThingId} but '{Short(type)}' on {thingId}. " +
                    "One kind must have one shape; refine the kind in the provider.",
                    first.Value.ThingId,
                    thingId);
                return null;
            }
        }

        return first?.Type;
    }

    // Unit and range, when all Things of the kind agree on them.
    private static string? FacetDoc(List<ValueInfo> types)
    {
        List<ValueInfo.Primitive?> primitives = [.. types.Select(t => t switch
        {
            ValueInfo.Primitive p => p,
            ValueInfo.Nullable { Inner: ValueInfo.Primitive p } => p,
            _ => null,
        })];

        if (primitives.Any(p => p is null) || primitives.Count == 0)
        {
            return null;
        }

        ValueInfo.Primitive first = primitives[0]!;
        if (primitives.Any(p => p!.Unit != first.Unit || p.Min != first.Min || p.Max != first.Max))
        {
            return null;
        }

        List<string> parts = [];
        if (first.Unit is not null)
        {
            parts.Add($"Unit: {first.Unit}.");
        }

        if (first.Min is not null || first.Max is not null)
        {
            parts.Add($"Range: {Format(first.Min)} to {Format(first.Max)}.");
        }

        return parts.Count == 0 ? null : string.Join(' ', parts);

        static string Format(double? value) => value?.ToString(CultureInfo.InvariantCulture) ?? "…";
    }

    private static string Unique(SharedClass shared, string name, string suffix)
    {
        string candidate = shared.MemberNames.Contains(name) ? name + suffix : name;
        for (int i = 2; shared.MemberNames.Contains(candidate); i++)
        {
            candidate = $"{name}{suffix}{i}";
        }

        shared.MemberNames.Add(candidate);
        return candidate;
    }

    private static string Short(string type) => type.Replace("global::", string.Empty, StringComparison.Ordinal);
}
