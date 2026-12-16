namespace Serenity.Discover.Generation;

/// <summary>A member of a generated container class: a Thing (leaf or container) or a group of leaves of one kind.</summary>
/// <param name="name">The C# member name.</param>
/// <param name="node">The Thing, for Thing members.</param>
/// <param name="group">The grouped leaves, for group members.</param>
internal sealed class ContainerMember(string name, ModelNode? node, List<ModelNode>? group)
{
    public string Name { get; set; } = name;

    public ModelNode? Node { get; } = node;

    public List<ModelNode>? Group { get; } = group;

    /// <summary>A Thing without children: created directly with its shared class.</summary>
    public bool IsLeaf => Node is { IsContainer: false };
}
