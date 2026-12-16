using System.Collections.Concurrent;
using System.Reflection;
using Serenity.Runtime;
using Serenity.Things;

namespace Serenity.Host.Ui;

/// <summary>A node of the model tree: a Thing, or a group/root that only holds Things.</summary>
public sealed record TreeNode(string Name, string Path, Thing? Thing, IReadOnlyList<TreeNode> Children);

/// <summary>A Thing with where it sits in the tree and which provider it comes from.</summary>
public sealed record ThingEntry(Thing Thing, string Path, string Provider);

/// <summary>A typed property of a Thing, read through reflection.</summary>
public sealed record PropertyView(string Name, Type ValueType, PropertyInfo Getter);

/// <summary>A command of a Thing (a method returning <see cref="CommandCall"/>).</summary>
public sealed record CommandView(string Name, MethodInfo Method, IReadOnlyList<ParameterInfo> Parameters);

/// <summary>Walks the generated model once: the tree, every Thing with its path, and each Thing type's properties and commands.</summary>
public sealed class ModelBrowser(ModelHandle model, ThingRegistry registry)
{
    private static readonly ConcurrentDictionary<Type, IReadOnlyList<PropertyView>> s_properties = new();

    // The property lists show for a Thing: the first of these it has, else its first property alphabetically.
    private static readonly string[] s_mainFirst = ["State", "Status", "Connected", "ActiveStreams", "ItemCount"];
    private static readonly ConcurrentDictionary<Type, IReadOnlyList<CommandView>> s_commands = new();
    private static readonly ConcurrentDictionary<(Type, string), (PropertyInfo Value, PropertyInfo Status, PropertyInfo Changed)> s_readers = new();

    private readonly Lazy<(IReadOnlyList<TreeNode> Roots, IReadOnlyList<ThingEntry> Things)> _walk = new(() => Walk(model.Model, registry));

    public IReadOnlyList<TreeNode> Roots => _walk.Value.Roots;

    public IReadOnlyList<ThingEntry> Things => _walk.Value.Things;

    public ThingEntry? Find(string id) => Things.FirstOrDefault(t => t.Thing.Id == id);

    public static string ProviderOf(Thing thing) => thing.Id[..Math.Max(0, thing.Id.IndexOf(':', StringComparison.Ordinal))] switch
    {
        "ha" => "HomeAssistant",
        "pve" => "Proxmox",
        "unifi" => "Unifi",
        "emby" => "Emby",
        "bnr" => "Bnr",
        "mqtt" => "Mqtt",
        var other => other,
    };

    public static IReadOnlyList<PropertyView> Properties(Thing thing) => s_properties.GetOrAdd(thing.GetType(), static type =>
        [.. type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.PropertyType.IsGenericType && p.PropertyType.GetGenericTypeDefinition() == typeof(ThingProperty<>))
            .OrderBy(p => Array.IndexOf(s_mainFirst, p.Name) is var i && i >= 0 ? i : s_mainFirst.Length)
            .ThenBy(p => p.Name, StringComparer.Ordinal)
            .Select(p => new PropertyView(p.Name, p.PropertyType.GetGenericArguments()[0], p))]);

    public static IReadOnlyList<CommandView> Commands(Thing thing) => s_commands.GetOrAdd(thing.GetType(), static type =>
        [.. type.GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .Where(m => m.ReturnType == typeof(CommandCall) && !m.IsSpecialName)
            .OrderBy(m => m.Name, StringComparer.Ordinal)
            .Select(m => new CommandView(m.Name, m, m.GetParameters()))]);

    /// <summary>The value, status and last change of a property, untyped.</summary>
    public static (object? Value, ValueStatus Status, DateTimeOffset? Changed) Read(Thing thing, PropertyView view)
    {
        object property = view.Getter.GetValue(thing)!;
        Type type = property.GetType();
        (PropertyInfo value, PropertyInfo status, PropertyInfo changed) = s_readers.GetOrAdd((type, view.Name), static key =>
            (key.Item1.GetProperty("Value")!, key.Item1.GetProperty("Status")!, key.Item1.GetProperty("LastChanged")!));
        ValueStatus s = (ValueStatus)status.GetValue(property)!;
        object? v;
        try
        {
            v = s == ValueStatus.Available ? value.GetValue(property) : null;
        }
        catch (TargetInvocationException ex) when (ex.InnerException is FormatException)
        {
            v = $"(can't convert: {ex.InnerException.Message})";
        }

        return (v, s, (DateTimeOffset?)changed.GetValue(property));
    }

    /// <summary>The property shown in lists: State or Status, else the first.</summary>
    public static PropertyView? MainProperty(Thing thing) => Properties(thing) is [var first, ..] ? first : null;

    private static (IReadOnlyList<TreeNode>, IReadOnlyList<ThingEntry>) Walk(object model, ThingRegistry registry)
    {
        List<ThingEntry> things = [];
        HashSet<Thing> seen = [];
        List<TreeNode> roots = [];

        foreach (PropertyInfo root in Children(model.GetType()))
        {
            if (root.GetValue(model) is { } value)
            {
                roots.Add(Node(root.Name, root.Name, value, things, seen));
            }
        }

        // Things created at runtime (MQTT entities), under their provider and kind: Mqtt / switch / Guest mode.
        foreach (IGrouping<string, Thing> provider in registry.All.Where(t => !seen.Contains(t)).GroupBy(ProviderOf, StringComparer.Ordinal).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            List<TreeNode> groups = [];
            foreach (IGrouping<string, Thing> kind in provider.GroupBy(t => t.Kind[(t.Kind.IndexOf('.', StringComparison.Ordinal) + 1)..], StringComparer.Ordinal).OrderBy(g => g.Key, StringComparer.Ordinal))
            {
                groups.Add(new TreeNode(kind.Key, $"{provider.Key}.{kind.Key}", null, [.. kind.OrderBy(t => t.Name, StringComparer.Ordinal).Select(t =>
                {
                    string path = $"{provider.Key}.{kind.Key}.{t.Name}";
                    things.Add(new ThingEntry(t, path, provider.Key));
                    return new TreeNode(t.Name, path, t, []);
                })]));
            }

            roots.Add(new TreeNode(provider.Key, provider.Key, null, groups));
        }

        return (roots, things);
    }

    private static TreeNode Node(string name, string path, object value, List<ThingEntry> things, HashSet<Thing> seen)
    {
        Thing? thing = value as Thing;
        if (thing is not null && seen.Add(thing))
        {
            things.Add(new ThingEntry(thing, path, ProviderOf(thing)));
        }

        List<TreeNode> children = [];
        foreach (PropertyInfo child in Children(value.GetType()))
        {
            if (child.GetValue(value) is { } childValue)
            {
                children.Add(Node(child.Name, $"{path}.{child.Name}", childValue, things, seen));
            }
        }

        return new TreeNode(name, path, thing, children);
    }

    // Properties leading further down the tree: Things and generated root/group classes; not values, events,
    // relations, the registry or the flat indexes.
    private static IEnumerable<PropertyInfo> Children(Type type) =>
        type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.GetIndexParameters().Length == 0
                && (typeof(Thing).IsAssignableFrom(p.PropertyType)
                    || (p.PropertyType.Namespace?.StartsWith("Serenity.Model", StringComparison.Ordinal) == true
                        && !p.PropertyType.Name.EndsWith("Index", StringComparison.Ordinal)
                        && p.PropertyType.IsClass)))
            .OrderBy(p => p.Name, StringComparer.Ordinal);
}
