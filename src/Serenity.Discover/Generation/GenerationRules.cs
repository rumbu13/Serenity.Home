namespace Serenity.Discover.Generation;

/// <summary>
/// The generator's interpretation rules. This is the only place that gives meaning to relation names, kinds and hints;
/// adding a source with new words means adding them here.
/// </summary>
internal static class GenerationRules
{
    /// <summary>Namespace of the generated navigation classes (<c>House</c>, <c>Infrastructure</c>, ...).</summary>
    public const string ModelNamespace = "Serenity.Model";

    /// <summary>
    /// Relations that place a Thing under another one in code, in priority order: when a Thing has several, the first wins
    /// (an HA entity goes under its device, not its area).
    /// </summary>
    public static IReadOnlyList<string> ContainmentRelations { get; } = ["device", "node", "area", "floor", "site", "cluster", "server"];

    /// <summary>
    /// A Thing's own <c>area</c> wins over its <c>device</c> when they differ: a light can be outside while the switch
    /// (device) that drives it is inside. Without its own area, or in the same area, the Thing stays under its device.
    /// </summary>
    public static (string Relation, string OverriddenBy) AreaOverride { get; } = ("device", "area");

    /// <summary>
    /// Containment relations along which a parent absorbs its only main child (an HA device absorbs its one main entity).
    /// </summary>
    public static IReadOnlySet<string> CollapsibleRelations { get; } = new HashSet<string>(StringComparer.Ordinal) { "device" };

    /// <summary>
    /// Relations to tags (HA labels, Proxmox tags). Their targets are not generated as Things; their names become the
    /// <c>Labels</c> of the Things that point to them, with typed constants in the generated <c>Labels</c> class.
    /// </summary>
    public static IReadOnlySet<string> LabelRelations { get; } = new HashSet<string>(StringComparer.Ordinal) { "label", "tag" };

    /// <summary>Kinds that are labels even when nothing points to them yet.</summary>
    public static IReadOnlySet<string> LabelKinds { get; } = new HashSet<string>(StringComparer.Ordinal) { "label", "tag" };

    /// <summary>A hint that marks a secondary Thing (diagnostic/config); secondary children are never absorbed.</summary>
    public const string SecondaryHint = "entity_category";

    /// <summary>The hint marking a Thing hidden in its source (HA hides a switch wrapped by "Switch as X").</summary>
    public const string HiddenHint = "hidden";

    /// <summary>
    /// Root class per kind for Things without a containment parent. A kind is looked up as is, then by its first segment
    /// (<c>sensor.temperature</c> → <c>sensor</c>). Kinds not listed go to a root named after their provider.
    /// </summary>
    public static IReadOnlyDictionary<string, string> KindRoots { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["floor"] = "House",
        ["area"] = "House",
        ["device"] = "House",
        ["person"] = "House",
        ["zone"] = "House",
        ["cluster"] = "Infrastructure",
        ["site"] = "Infrastructure",
        ["node"] = "Infrastructure",
        ["lxc"] = "Infrastructure",
        ["qemu"] = "Infrastructure",
        ["storage"] = "Infrastructure",
        ["homeassistant"] = "Services",
        ["emby"] = "Services",
        ["sonarr"] = "Services",
        ["radarr"] = "Services",
        ["weather"] = "Online",
        ["rates"] = "Online",
    };

    /// <summary>Namespace of a provider's generated Thing classes, enumerations and records.</summary>
    /// <param name="provider">The provider name.</param>
    public static string TypesNamespace(string provider) => $"{ModelNamespace}.Types.{Naming.Pascal(provider)}";

    /// <summary>The root for a parentless Thing.</summary>
    /// <param name="kind">The Thing's kind.</param>
    /// <param name="provider">The Thing's provider.</param>
    public static string RootFor(string kind, string provider)
    {
        if (KindRoots.TryGetValue(kind, out string? root))
        {
            return root;
        }

        int dot = kind.IndexOf('.', StringComparison.Ordinal);
        return dot > 0 && KindRoots.TryGetValue(kind[..dot], out root) ? root : Naming.Pascal(provider);
    }
}
