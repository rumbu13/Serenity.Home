using Serenity.Discovery;

namespace Serenity.Discover.Generation;

/// <summary>A Thing placed in the code tree.</summary>
/// <param name="info">What the provider reported.</param>
/// <param name="provider">The provider name.</param>
internal sealed class ModelNode(ThingInfo info, string provider)
{
    public ThingInfo Info { get; } = info;

    public string Provider { get; } = provider;

    /// <summary>The containment parent; <see langword="null"/> for Things directly under a root.</summary>
    public ModelNode? Parent { get; set; }

    /// <summary>The relation that placed this Thing under <see cref="Parent"/>.</summary>
    public string? ParentRelation { get; set; }

    /// <summary>Children placed under this Thing (absorbed children excluded).</summary>
    public List<ModelNode> Children { get; } = [];

    /// <summary>The only main child, absorbed into this Thing; its members and class are used for this node.</summary>
    public ModelNode? Absorbed { get; set; }

    /// <summary>Label names of this Thing and, when it absorbed a child, of that child.</summary>
    public List<string> Labels { get; } = [];

    /// <summary>The root class, for Things without a parent.</summary>
    public string? Root { get; set; }

    /// <summary>The C# member name of this Thing in its container.</summary>
    public string Identifier { get; set; } = string.Empty;

    /// <summary>The Thing whose class and members this node uses: the absorbed child, or itself.</summary>
    public ThingInfo Shape => Absorbed?.Info ?? Info;

    /// <summary>Whether this node needs its own class, because it has children.</summary>
    public bool IsContainer => Children.Count > 0;

    /// <summary>Whether the source marks this Thing as secondary (diagnostic or config).</summary>
    public bool IsSecondary => Info.Hints.ContainsKey(GenerationRules.SecondaryHint);

    /// <summary>Hidden in its source; never chosen as a device's main entity.</summary>
    public bool IsHidden => Info.Hints.ContainsKey(GenerationRules.HiddenHint);

    /// <summary>The name used for the identifier and for prefix stripping.</summary>
    public string DisplayName => string.IsNullOrWhiteSpace(Info.Name) ? IdName(Info.Id) : Info.Name;

    private static string IdName(string id)
    {
        int separator = id.LastIndexOfAny([':', '.', '/']);
        return separator >= 0 ? id[(separator + 1)..] : id;
    }
}
