namespace Serenity.Description;

public enum Severity
{
    Warning,
    Error,
}

public sealed record ModelProblem(Severity Severity, string Provider, string? ThingId, string Message)
{
    public override string ToString() => $"{Severity.ToString().ToLowerInvariant()}: {Provider}{(ThingId is null ? "" : $" {ThingId}")}: {Message}";
}

/// <summary>
/// Checks provider models against the specification: names, relations, types, units and conformance to the
/// capability catalog. Takes every provider at once, since relations may cross providers.
/// </summary>
public static class ModelValidator
{
    private static readonly RelationType[] s_single = [RelationType.PartOf, RelationType.LocatedIn, RelationType.HostedBy, RelationType.ConnectedTo];

    public static IReadOnlyList<ModelProblem> Validate(IReadOnlyList<ProviderModel> models)
    {
        List<ModelProblem> problems = [];
        HashSet<string> ids = new(StringComparer.Ordinal);

        foreach (ProviderModel model in models)
        {
            foreach (ThingDescription thing in model.Things)
            {
                if (!ids.Add(thing.Id))
                {
                    problems.Add(new(Severity.Error, model.Provider, thing.Id, "Id used more than once."));
                }
            }
        }

        foreach (ProviderModel model in models)
        {
            new ProviderCheck(model, ids, problems).Run();
        }

        return problems;
    }

    private sealed class ProviderCheck(ProviderModel model, HashSet<string> allIds, List<ModelProblem> problems)
    {
        private readonly Dictionary<string, NamedType> _types = new(StringComparer.Ordinal);

        public void Run()
        {
            CheckTypes();
            foreach (ThingDescription thing in model.Things)
            {
                CheckThing(thing);
            }

            CheckKindShapes();
        }

        private void Add(Severity severity, string? thingId, string message) => problems.Add(new(severity, model.Provider, thingId, message));

        private void CheckTypes()
        {
            foreach (NamedType type in model.Types)
            {
                if (!Names.IsIdentifier(type.Name))
                {
                    Add(Severity.Error, null, $"Type name '{type.Name}' is not an identifier.");
                }

                if (Capabilities.FindType(type.Name) is not null)
                {
                    Add(Severity.Error, null, $"Type '{type.Name}' is defined by the capability catalog; use the catalog's type or rename it.");
                }
                else if (!_types.TryAdd(type.Name, type))
                {
                    Add(Severity.Error, null, $"Type '{type.Name}' is defined more than once.");
                }
            }

            foreach (RecordType record in model.Types.OfType<RecordType>())
            {
                foreach (Member member in record.Members)
                {
                    CheckType(member.Type, null, $"{record.Name}.{member.Name}");
                }

                if (ContainsItself(record.Name, record, []))
                {
                    Add(Severity.Error, null, $"Record '{record.Name}' contains itself.");
                }
            }
        }

        private bool ContainsItself(string name, RecordType record, HashSet<string> seen)
        {
            foreach (Member member in record.Members)
            {
                foreach (string referenced in References(member.Type))
                {
                    if (referenced == name)
                    {
                        return true;
                    }

                    if (seen.Add(referenced) && Resolve(referenced) is RecordType inner && ContainsItself(name, inner, seen))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static IEnumerable<string> References(TypeRef type) => type switch
        {
            TypeRef.Ref reference => [reference.Name],
            TypeRef.ListOf list => References(list.Item),
            TypeRef.MapOf map => References(map.Key).Concat(References(map.Value)),
            TypeRef.NullableOf nullable => References(nullable.Inner),
            _ => [],
        };

        private NamedType? Resolve(string name) => _types.GetValueOrDefault(name) ?? Capabilities.FindType(name);

        private void CheckType(TypeRef type, string? thingId, string where, bool isReturn = false)
        {
            switch (type)
            {
                case TypeRef.Primitive { Unit: { } unit } primitive:
                    if (!primitive.IsNumeric)
                    {
                        Add(Severity.Error, thingId, $"{where}: only numbers have units.");
                    }
                    else if (!Quantities.IsKnownUnit(unit))
                    {
                        Add(Severity.Warning, thingId, $"{where}: unit '{unit}' is not on the fixed list.");
                    }

                    break;
                case TypeRef.Ref { Name: Capabilities.Task } when isReturn:
                    break;
                case TypeRef.Ref reference when Resolve(reference.Name) is null:
                    Add(Severity.Error, thingId, $"{where}: type '{reference.Name}' is not defined.");
                    break;
                case TypeRef.ListOf list:
                    CheckType(list.Item, thingId, where);
                    break;
                case TypeRef.MapOf map:
                    if (map.Key is not (TypeRef.Primitive { Kind: PrimitiveKind.String } or TypeRef.Ref))
                    {
                        Add(Severity.Error, thingId, $"{where}: a map key is a string or an enumeration.");
                    }

                    CheckType(map.Key, thingId, where);
                    CheckType(map.Value, thingId, where);
                    break;
                case TypeRef.NullableOf nullable:
                    CheckType(nullable.Inner, thingId, where, isReturn);
                    break;
            }
        }

        private void CheckThing(ThingDescription thing)
        {
            if (!Names.IsIdentifier(thing.Name))
            {
                Add(Severity.Error, thing.Id, $"Name '{thing.Name}' is not an identifier.");
            }

            if (string.IsNullOrWhiteSpace(thing.Kind))
            {
                Add(Severity.Error, thing.Id, "Kind is empty.");
            }

            foreach (RelationType type in s_single)
            {
                if (thing.Relations.Count(r => r.Type == type) > 1)
                {
                    Add(Severity.Error, thing.Id, $"More than one '{type}' relation.");
                }
            }

            foreach (Relation relation in thing.Relations)
            {
                if (!allIds.Contains(relation.Target))
                {
                    Add(Severity.Warning, thing.Id, $"Relation {relation.Type} → '{relation.Target}': no such Thing.");
                }
            }

            HashSet<string> members = new(StringComparer.Ordinal);
            foreach (string name in thing.Properties.Select(p => p.Name).Concat(thing.Commands.Select(c => c.Name)).Concat(thing.Events.Select(e => e.Name)))
            {
                if (!Names.IsIdentifier(name))
                {
                    Add(Severity.Error, thing.Id, $"Member name '{name}' is not an identifier.");
                }

                if (!members.Add(name))
                {
                    Add(Severity.Error, thing.Id, $"Member '{name}' is defined more than once.");
                }
            }

            foreach (PropertyDescription property in thing.Properties)
            {
                CheckType(property.Type, thing.Id, property.Name);
            }

            foreach (CommandDescription command in thing.Commands)
            {
                foreach (ParameterDescription parameter in command.Parameters)
                {
                    if (!Names.IsIdentifier(parameter.Name))
                    {
                        Add(Severity.Error, thing.Id, $"{command.Name}: parameter '{parameter.Name}' is not an identifier.");
                    }

                    CheckType(parameter.Type, thing.Id, $"{command.Name}({parameter.Name})");
                }

                if (command.Parameters.Select(p => p.Name).Distinct(StringComparer.Ordinal).Count() != command.Parameters.Count)
                {
                    Add(Severity.Error, thing.Id, $"{command.Name}: a parameter name is used twice.");
                }

                if (command.Returns is { } returns)
                {
                    CheckType(returns, thing.Id, $"{command.Name} result", isReturn: true);
                }
            }

            foreach (EventDescription e in thing.Events)
            {
                if (e.Payload is { } payload)
                {
                    CheckType(payload, thing.Id, e.Name);
                }
            }

            CheckCapabilities(thing);
        }

        private void CheckCapabilities(ThingDescription thing)
        {
            HashSet<string> declared = new(StringComparer.Ordinal);
            foreach (CapabilityUse use in thing.Capabilities)
            {
                if (!declared.Add(use.Name))
                {
                    Add(Severity.Error, thing.Id, $"Capability '{use.Name}' declared twice.");
                    continue;
                }

                if (Capabilities.Find(use.Name) is not { } definition)
                {
                    Add(Severity.Error, thing.Id, $"Capability '{use.Name}' is not in the catalog.");
                    continue;
                }

                CheckArgument(thing, use, definition);
                CheckConformance(thing, use, definition);
            }

            // Members tagged with a capability the Thing doesn't declare.
            IEnumerable<(string Name, string? Capability)> members = thing.Properties.Select(p => (p.Name, p.Capability))
                .Concat(thing.Commands.Select(c => (c.Name, c.Capability)))
                .Concat(thing.Events.Select(e => (e.Name, e.Capability)));

            foreach ((string name, string? capability) in members)
            {
                if (capability is not null && !declared.Contains(capability))
                {
                    Add(Severity.Error, thing.Id, $"'{name}' belongs to capability '{capability}', which the Thing doesn't declare.");
                }
            }
        }

        private void CheckArgument(ThingDescription thing, CapabilityUse use, CapabilityDefinition definition)
        {
            string? value = definition.Argument?.Name switch
            {
                "quantity" => use.Quantity,
                "purpose" => use.Purpose,
                _ => null,
            };

            if (definition.Argument is null)
            {
                if (use.Quantity is not null || use.Purpose is not null)
                {
                    Add(Severity.Error, thing.Id, $"Capability '{use.Name}' takes no argument.");
                }
            }
            else if (value is null)
            {
                Add(Severity.Error, thing.Id, $"Capability '{use.Name}' needs its {definition.Argument.Name}.");
            }
            else if (!definition.Argument.Values.Contains(value, StringComparer.Ordinal))
            {
                Add(Severity.Error, thing.Id, $"Capability '{use.Name}': '{value}' is not a known {definition.Argument.Name}.");
            }
        }

        private void CheckConformance(ThingDescription thing, CapabilityUse use, CapabilityDefinition definition)
        {
            foreach (PropertyDescription expected in definition.Properties)
            {
                PropertyDescription? actual = thing.Properties.FirstOrDefault(p => p.Name == expected.Name);
                if (actual is null)
                {
                    Add(Severity.Error, thing.Id, $"Capability '{use.Name}' needs property '{expected.Name}'.");
                    continue;
                }

                TypeRef expectedType = expected.Type;
                if (use.Name == "Measurement" && Quantities.Find(use.Quantity ?? "") is { } quantity)
                {
                    expectedType = TypeRef.Double with { Unit = quantity.Unit };
                    if (quantity.Name == Quantities.Money)
                    {
                        // Money keeps the currency as its unit.
                        string? currency = (actual.Type as TypeRef.Primitive)?.Unit;
                        expectedType = TypeRef.Double with { Unit = currency };
                        if (currency is null || !Quantities.IsCurrency(currency))
                        {
                            Add(Severity.Error, thing.Id, "Measurement of money needs an ISO currency code as unit.");
                        }
                    }
                }

                if (!SameShape(expectedType, actual.Type))
                {
                    Add(Severity.Error, thing.Id, $"'{expected.Name}' must be {Describe(expectedType)} for capability '{use.Name}', not {Describe(actual.Type)}.");
                }

                if (actual.Writable != expected.Writable || actual.Capability != use.Name)
                {
                    Add(Severity.Error, thing.Id, $"'{expected.Name}' must be {(expected.Writable ? "writable" : "read-only")} and tagged with capability '{use.Name}'.");
                }
            }

            foreach (CommandDescription expected in definition.Commands)
            {
                CommandDescription? actual = thing.Commands.FirstOrDefault(c => c.Name == expected.Name);
                if (actual is null
                    || actual.Capability != use.Name
                    || actual.Parameters.Count != expected.Parameters.Count
                    || actual.Parameters.Zip(expected.Parameters).Any(p => p.First.Name != p.Second.Name || !SameShape(p.First.Type, p.Second.Type))
                    || !SameShape(actual.Returns, expected.Returns))
                {
                    Add(Severity.Error, thing.Id, $"Capability '{use.Name}' needs command '{expected.Name}' as the catalog defines it.");
                }
            }

            foreach (EventDescription expected in definition.Events)
            {
                EventDescription? actual = thing.Events.FirstOrDefault(e => e.Name == expected.Name);
                if (actual is null || actual.Capability != use.Name || !SameShape(actual.Payload, expected.Payload))
                {
                    Add(Severity.Error, thing.Id, $"Capability '{use.Name}' needs event '{expected.Name}' as the catalog defines it.");
                }
            }
        }

        // One kind has one shape: the same member name has the same type on every Thing of the kind.
        private void CheckKindShapes()
        {
            foreach (IGrouping<string, ThingDescription> kind in model.Things.GroupBy(t => t.Kind, StringComparer.Ordinal))
            {
                Dictionary<string, (TypeRef Type, string ThingId)> seen = new(StringComparer.Ordinal);
                foreach (ThingDescription thing in kind)
                {
                    foreach (PropertyDescription property in thing.Properties)
                    {
                        if (!seen.TryAdd(property.Name, (property.Type, thing.Id)) && !SameShape(seen[property.Name].Type, property.Type))
                        {
                            Add(Severity.Error, thing.Id, $"Kind '{kind.Key}': '{property.Name}' is {Describe(property.Type)} here but {Describe(seen[property.Name].Type)} on {seen[property.Name].ThingId}.");
                        }
                    }
                }
            }
        }

        // Same structure and unit; ranges may differ (a thermostat's limits).
        private static bool SameShape(TypeRef? a, TypeRef? b) => (a, b) switch
        {
            (null, null) => true,
            (TypeRef.Primitive x, TypeRef.Primitive y) => x.Kind == y.Kind && x.Unit == y.Unit,
            (TypeRef.Ref x, TypeRef.Ref y) => x.Name == y.Name,
            (TypeRef.ListOf x, TypeRef.ListOf y) => SameShape(x.Item, y.Item),
            (TypeRef.MapOf x, TypeRef.MapOf y) => SameShape(x.Key, y.Key) && SameShape(x.Value, y.Value),
            (TypeRef.NullableOf x, TypeRef.NullableOf y) => SameShape(x.Inner, y.Inner),
            _ => false,
        };

        private static string Describe(TypeRef? type) => type switch
        {
            null => "nothing",
            TypeRef.Primitive p => p.Unit is null ? p.Kind.ToString().ToLowerInvariant() : $"{p.Kind.ToString().ToLowerInvariant()} {p.Unit}",
            TypeRef.Ref r => r.Name,
            TypeRef.ListOf l => $"list of {Describe(l.Item)}",
            TypeRef.MapOf m => $"map {Describe(m.Key)} → {Describe(m.Value)}",
            TypeRef.NullableOf n => $"{Describe(n.Inner)}?",
            _ => type.ToString(),
        };
    }
}
