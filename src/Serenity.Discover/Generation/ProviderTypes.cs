using Serenity.Discovery;

namespace Serenity.Discover.Generation;

/// <summary>
/// Renders value types as C# and collects the enumerations and records a provider uses, emitted once in its types namespace.
/// The same name with a different structure is an error.
/// </summary>
/// <param name="provider">The provider name.</param>
/// <param name="diagnostics">Where conflicts are reported.</param>
internal sealed class ProviderTypes(string provider, Diagnostics diagnostics)
{
    private static readonly Dictionary<Type, string> s_aliases = new()
    {
        [typeof(bool)] = "bool",
        [typeof(byte)] = "byte",
        [typeof(sbyte)] = "sbyte",
        [typeof(short)] = "short",
        [typeof(ushort)] = "ushort",
        [typeof(int)] = "int",
        [typeof(uint)] = "uint",
        [typeof(long)] = "long",
        [typeof(ulong)] = "ulong",
        [typeof(float)] = "float",
        [typeof(double)] = "double",
        [typeof(decimal)] = "decimal",
        [typeof(char)] = "char",
        [typeof(string)] = "string",
        [typeof(Guid)] = "global::System.Guid",
        [typeof(DateTime)] = "global::System.DateTime",
        [typeof(DateTimeOffset)] = "global::System.DateTimeOffset",
        [typeof(DateOnly)] = "global::System.DateOnly",
        [typeof(TimeOnly)] = "global::System.TimeOnly",
        [typeof(TimeSpan)] = "global::System.TimeSpan",
        [typeof(Uri)] = "global::System.Uri",
    };

    public string Provider { get; } = provider;

    public string Namespace { get; } = GenerationRules.TypesNamespace(provider);

    /// <summary>Enumerations by C# name: the raw values in order.</summary>
    public SortedDictionary<string, IReadOnlyList<string>> Enumerations { get; } = new(StringComparer.Ordinal);

    /// <summary>Records by C# name: members as (C# name, C# type).</summary>
    public SortedDictionary<string, IReadOnlyList<(string Name, string Type)>> Records { get; } = new(StringComparer.Ordinal);

    /// <summary>The C# type of a value, registering any enumeration or record it uses.</summary>
    /// <param name="type">The value type.</param>
    /// <param name="thingId">The Thing that uses it, for error messages.</param>
    /// <param name="member">The member that uses it, for error messages.</param>
    public string Render(ValueInfo type, string thingId, string member) => Render(type, new Usage(thingId, member));

    private string Render(ValueInfo type, Usage where) => type switch
    {
        ValueInfo.Primitive p => s_aliases[p.Type],
        ValueInfo.Enumeration e => RegisterEnumeration(e, where),
        ValueInfo.Record r => RegisterRecord(r, where, []),
        ValueInfo.List l => $"global::System.Collections.Generic.IReadOnlyList<{Render(l.Item, where)}>",
        ValueInfo.Map m => $"global::System.Collections.Generic.IReadOnlyDictionary<{Render(m.Key, where)}, {Render(m.Value, where)}>",
        ValueInfo.Nullable n => Nullable(Render(n.Inner, where)),
        _ => throw new NotSupportedException($"Unknown value type {type.GetType().Name}."),
    };

    /// <summary>Makes a rendered type nullable (once).</summary>
    public static string Nullable(string rendered) => rendered.EndsWith('?') ? rendered : rendered + "?";

    private string RegisterEnumeration(ValueInfo.Enumeration enumeration, Usage where)
    {
        string name = Naming.Pascal(enumeration.Name);
        if (Enumerations.TryGetValue(name, out IReadOnlyList<string>? existing))
        {
            if (!existing.SequenceEqual(enumeration.Values, StringComparer.Ordinal))
            {
                diagnostics.Error($"{Provider}: enumeration '{name}' is defined twice with different values (again at {where}).", where.ThingId);
            }
        }
        else
        {
            Enumerations[name] = enumeration.Values;
        }

        return $"global::{Namespace}.{name}";
    }

    private string RegisterRecord(ValueInfo.Record record, Usage where, HashSet<string> inProgress)
    {
        string name = Naming.Pascal(record.Name);
        if (!inProgress.Add(name))
        {
            diagnostics.Error($"{Provider}: record '{name}' contains itself (at {where}); records may not be recursive.", where.ThingId);
            return "object";
        }

        List<(string Name, string Type)> members = [];
        foreach (NamedValue member in record.Members)
        {
            string memberType = member.Type is ValueInfo.Record nested
                ? RegisterRecord(nested, where, inProgress)
                : Render(member.Type, where);
            members.Add((Naming.Pascal(member.Name), memberType));
        }

        inProgress.Remove(name);

        if (Records.TryGetValue(name, out IReadOnlyList<(string Name, string Type)>? existing))
        {
            if (!existing.SequenceEqual(members))
            {
                diagnostics.Error($"{Provider}: record '{name}' is defined twice with different members (again at {where}).", where.ThingId);
            }
        }
        else
        {
            Records[name] = members;
        }

        return $"global::{Namespace}.{name}";
    }
}
