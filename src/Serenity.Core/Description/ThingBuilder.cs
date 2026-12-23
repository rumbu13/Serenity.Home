using Serenity.Discovery;

namespace Serenity.Description;

/// <summary>
/// Converts a provider's raw types (<see cref="ValueInfo"/>) to <see cref="TypeRef"/>s and collects the provider's
/// named types. Raw type names can be mapped to catalog types or renamed.
/// </summary>
public sealed class TypeCollector
{
    private readonly Dictionary<string, NamedType> _types = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _renames = new(StringComparer.Ordinal);

    /// <summary>
    /// Maps a raw type name to another name: a catalog type (<c>PlayState</c>), or a new name to avoid a clash with
    /// one (<c>MediaItem</c> → <c>EmbyItem</c>). A catalog type is referenced, not defined.
    /// </summary>
    public TypeCollector Rename(string rawName, string name)
    {
        _renames[rawName] = name;
        return this;
    }

    public IReadOnlyList<NamedType> Types => [.. _types.Values.OrderBy(t => t.Name, StringComparer.Ordinal)];

    /// <summary>The collected types that <paramref name="things"/> use, directly or through other types.</summary>
    public IReadOnlyList<NamedType> UsedBy(IEnumerable<ThingDescription> things)
    {
        HashSet<string> used = new(StringComparer.Ordinal);
        Stack<TypeRef> pending = new(things.SelectMany(t => t.Properties.Select(p => p.Type)
            .Concat(t.Commands.SelectMany(c => c.Parameters.Select(p => p.Type)))
            .Concat(t.Commands.Select(c => c.Returns).OfType<TypeRef>())
            .Concat(t.Events.Select(e => e.Payload).OfType<TypeRef>())));

        while (pending.TryPop(out TypeRef? type))
        {
            switch (type)
            {
                case TypeRef.Ref reference when used.Add(reference.Name) && _types.TryGetValue(reference.Name, out NamedType? named) && named is RecordType record:
                    record.Members.ToList().ForEach(m => pending.Push(m.Type));
                    break;
                case TypeRef.ListOf list:
                    pending.Push(list.Item);
                    break;
                case TypeRef.MapOf map:
                    pending.Push(map.Key);
                    pending.Push(map.Value);
                    break;
                case TypeRef.NullableOf nullable:
                    pending.Push(nullable.Inner);
                    break;
            }
        }

        return [.. Types.Where(t => used.Contains(t.Name))];
    }

    public TypeRef Convert(ValueInfo value) => value switch
    {
        ValueInfo.Primitive primitive => new TypeRef.Primitive(KindOf(primitive.Type))
        {
            Unit = primitive.Unit,
            Min = primitive.Min,
            Max = primitive.Max,
            Step = primitive.Step,
        },
        ValueInfo.Enumeration enumeration => Define(enumeration.Name, name => new EnumType(name, enumeration.Values)),
        ValueInfo.Record record => Define(record.Name, name => new RecordType(name, [.. record.Members.Select(m => new Member(m.Name, Convert(m.Type)))])),
        ValueInfo.List list => new TypeRef.ListOf(Convert(list.Item)),
        ValueInfo.Map map => new TypeRef.MapOf(Convert(map.Key), Convert(map.Value)),
        ValueInfo.Nullable nullable => new TypeRef.NullableOf(Convert(nullable.Inner)),
        _ => throw new ArgumentException($"Unknown value type {value}.", nameof(value)),
    };

    private TypeRef.Ref Define(string rawName, Func<string, NamedType> create)
    {
        string name = _renames.GetValueOrDefault(rawName, rawName);
        if (Capabilities.FindType(name) is not null || _types.ContainsKey(name))
        {
            return TypeRef.Of(name);
        }

        NamedType type = create(name);
        if (!_types.TryAdd(name, type) && !Equivalent(_types[name], type))
        {
            throw new InvalidOperationException($"Type '{name}' is defined twice with different shapes.");
        }

        return TypeRef.Of(name);
    }

    private static bool Equivalent(NamedType a, NamedType b) => (a, b) switch
    {
        (EnumType x, EnumType y) => x.Values.SequenceEqual(y.Values, StringComparer.Ordinal),
        (RecordType x, RecordType y) => x.Members.SequenceEqual(y.Members),
        _ => false,
    };

    private static PrimitiveKind KindOf(Type type) => type switch
    {
        _ when type == typeof(bool) => PrimitiveKind.Bool,
        _ when type == typeof(byte) || type == typeof(sbyte) || type == typeof(short) || type == typeof(ushort) || type == typeof(int) => PrimitiveKind.Int,
        _ when type == typeof(uint) || type == typeof(long) || type == typeof(ulong) => PrimitiveKind.Long,
        _ when type == typeof(float) || type == typeof(double) => PrimitiveKind.Double,
        _ when type == typeof(decimal) => PrimitiveKind.Decimal,
        _ when type == typeof(char) || type == typeof(string) => PrimitiveKind.String,
        _ when type == typeof(Guid) => PrimitiveKind.Guid,
        _ when type == typeof(DateTime) || type == typeof(DateTimeOffset) => PrimitiveKind.DateTime,
        _ when type == typeof(DateOnly) => PrimitiveKind.Date,
        _ when type == typeof(TimeOnly) => PrimitiveKind.Time,
        _ when type == typeof(TimeSpan) => PrimitiveKind.Duration,
        _ when type == typeof(Uri) => PrimitiveKind.Uri,
        _ => throw new ArgumentException($"'{type}' is not a primitive.", nameof(type)),
    };
}

/// <summary>
/// Builds a <see cref="ThingDescription"/> from a provider's raw <see cref="ThingInfo"/>: its members are copied, then
/// capabilities replace the source's own members for the same values.
/// </summary>
public sealed class ThingBuilder
{
    private readonly List<CapabilityUse> _capabilities = [];
    private readonly List<PropertyDescription> _capabilityProperties = [];
    private readonly List<CommandDescription> _capabilityCommands = [];
    private readonly List<EventDescription> _capabilityEvents = [];
    private readonly List<PropertyDescription> _properties;
    private readonly List<CommandDescription> _commands;
    private readonly List<EventDescription> _events;

    public ThingBuilder(ThingInfo raw, TypeCollector types)
    {
        ArgumentNullException.ThrowIfNull(raw);
        ArgumentNullException.ThrowIfNull(types);

        Id = raw.Id;
        DisplayName = raw.Name;
        Name = Names.Pascal(raw.Name);
        Kind = raw.Kind;
        Raw = raw;

        _properties = [.. raw.Properties.Select(p => new PropertyDescription(Names.Pascal(p.Name), types.Convert(p.Type)))];
        _commands = [.. raw.Commands.Select(c => new CommandDescription(Names.Pascal(c.Name))
        {
            Parameters = [.. c.Parameters.Select(p => new ParameterDescription(Names.Camel(p.Name), types.Convert(p.Type)))],
        })];
        _events = [.. raw.Events.Select(e => new EventDescription(Names.Pascal(e.Name)) { Payload = e.Payload is null ? null : types.Convert(e.Payload) })];
    }

    /// <summary>The raw Thing, with the provider's private hints.</summary>
    public ThingInfo Raw { get; }

    public string Id { get; }

    public string Name { get; set; }

    public string DisplayName { get; set; }

    public string Kind { get; set; }

    public ThingRole Role { get; set; }

    public bool Hidden { get; set; }

    public List<Relation> Relations { get; } = [];

    public bool HasMember(string name) =>
        _properties.Any(p => p.Name == name) || _commands.Any(c => c.Name == name) || _events.Any(e => e.Name == name);

    /// <summary>
    /// Declares a capability: its members are added as the catalog defines them, and the source's own members in
    /// <paramref name="replaces"/> are removed (their values now come through the capability).
    /// </summary>
    /// <param name="unit">For <c>Measurement</c> of money: the currency code.</param>
    public ThingBuilder Capability(string name, string? quantity = null, string? purpose = null, string? unit = null, params string[] replaces)
    {
        CapabilityDefinition definition = Capabilities.Get(name);
        _capabilities.Add(new CapabilityUse(name) { Quantity = quantity, Purpose = purpose });

        foreach (PropertyDescription property in definition.Properties)
        {
            TypeRef type = property.Type;
            if (name == "Measurement" && quantity is not null)
            {
                type = TypeRef.Double with { Unit = quantity == Quantities.Money ? unit : Quantities.Find(quantity)?.Unit };
            }

            _capabilityProperties.Add(property with { Type = type });
        }

        _capabilityCommands.AddRange(definition.Commands);
        _capabilityEvents.AddRange(definition.Events);
        return Remove([.. replaces, .. definition.MemberNames]);
    }

    /// <summary>Removes the source's own members (properties, commands or events) with these names.</summary>
    public ThingBuilder Remove(params string[] names)
    {
        _properties.RemoveAll(p => names.Contains(p.Name));
        _commands.RemoveAll(c => names.Contains(c.Name));
        _events.RemoveAll(e => names.Contains(e.Name));
        return this;
    }

    /// <summary>Marks the source's own properties as writable.</summary>
    public ThingBuilder Writable(params string[] names)
    {
        for (int i = 0; i < _properties.Count; i++)
        {
            if (names.Contains(_properties[i].Name))
            {
                _properties[i] = _properties[i] with { Writable = true };
            }
        }

        return this;
    }

    /// <summary>Renames one of the source's own members.</summary>
    public ThingBuilder RenameMember(string name, string newName)
    {
        int index = _properties.FindIndex(p => p.Name == name);
        if (index >= 0)
        {
            _properties[index] = _properties[index] with { Name = newName };
        }

        index = _commands.FindIndex(c => c.Name == name);
        if (index >= 0)
        {
            _commands[index] = _commands[index] with { Name = newName };
        }

        index = _events.FindIndex(e => e.Name == name);
        if (index >= 0)
        {
            _events[index] = _events[index] with { Name = newName };
        }

        return this;
    }

    public ThingBuilder Returns(string command, TypeRef type)
    {
        int index = _commands.FindIndex(c => c.Name == command);
        if (index >= 0)
        {
            _commands[index] = _commands[index] with { Returns = type };
        }

        return this;
    }

    public ThingBuilder Add(PropertyDescription property)
    {
        _properties.Add(property);
        return this;
    }

    public ThingBuilder Add(CommandDescription command)
    {
        _commands.Add(command);
        return this;
    }

    public ThingBuilder Add(EventDescription e)
    {
        _events.Add(e);
        return this;
    }

    public ThingBuilder Relate(RelationType type, string? target)
    {
        if (target is not null)
        {
            Relations.Add(new Relation(type, target));
        }

        return this;
    }

    public ThingDescription Build() => new(Id, Name, DisplayName, Kind)
    {
        Role = Role,
        Hidden = Hidden,
        Capabilities = [.. _capabilities],
        Relations = [.. Relations],
        Properties = [.. _capabilityProperties, .. _properties],
        Commands = [.. _capabilityCommands, .. _commands],
        Events = [.. _capabilityEvents, .. _events],
    };
}
