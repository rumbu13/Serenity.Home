namespace Serenity.Discover.Generation;

/// <summary>
/// Builds the code tree: who is under whom (containment relations), which root parentless Things go to, which parents
/// absorb their only main child, and the C# name of every node.
/// </summary>
internal static class ModelTree
{
    /// <summary>Builds the tree. Returns the Things directly under each root, by root name.</summary>
    public static Dictionary<string, List<ModelNode>> Build(IReadOnlyList<ModelNode> nodes, Diagnostics diagnostics)
    {
        Dictionary<string, ModelNode> byId = new(StringComparer.Ordinal);
        foreach (ModelNode node in nodes)
        {
            if (!byId.TryAdd(node.Info.Id, node))
            {
                diagnostics.Error($"Duplicate Thing id '{node.Info.Id}' (providers {byId[node.Info.Id].Provider} and {node.Provider}).", node.Info.Id);
            }
        }

        foreach (ModelNode node in nodes)
        {
            PlaceUnderParent(node, byId, diagnostics);
        }

        DetectCycles(nodes, diagnostics);

        foreach (ModelNode node in nodes)
        {
            node.Parent?.Children.Add(node);
        }

        foreach (ModelNode node in nodes)
        {
            AbsorbMainChild(node);
        }

        Dictionary<string, List<ModelNode>> roots = new(StringComparer.Ordinal);
        foreach (ModelNode node in nodes.Where(n => n.Parent is null))
        {
            node.Root = GenerationRules.RootFor(node.Info.Kind, node.Provider);
            if (!roots.TryGetValue(node.Root, out List<ModelNode>? members))
            {
                roots[node.Root] = members = [];
            }

            members.Add(node);
        }

        foreach (ModelNode node in nodes)
        {
            node.Identifier = Naming.Pascal(StripAncestorPrefix(node));
        }

        return roots;
    }

    // The first containment relation (in rule order) whose target exists decides the parent.
    private static void PlaceUnderParent(ModelNode node, Dictionary<string, ModelNode> byId, Diagnostics diagnostics)
    {
        foreach (string relation in GenerationRules.ContainmentRelations)
        {
            string? target = node.Info.Relations.FirstOrDefault(r => r.Name == relation)?.Target;
            if (target is null)
            {
                continue;
            }

            if (!byId.TryGetValue(target, out ModelNode? parent))
            {
                diagnostics.Warn($"{node.Info.Id}: '{relation}' points to unknown Thing '{target}'; ignored.", node.Info.Id);
                continue;
            }

            node.Parent = parent;
            node.ParentRelation = relation;
            break;
        }

        // A Thing's own area wins over its device when they differ (or the device has none): light outside, switch inside.
        (string overridden, string by) = GenerationRules.AreaOverride;
        if (node.ParentRelation == overridden
            && node.Info.Relations.FirstOrDefault(r => r.Name == by)?.Target is { } ownArea
            && node.Parent!.Info.Relations.FirstOrDefault(r => r.Name == by)?.Target != ownArea)
        {
            if (byId.TryGetValue(ownArea, out ModelNode? area))
            {
                node.Parent = area;
                node.ParentRelation = by;
            }
            else
            {
                diagnostics.Warn($"{node.Info.Id}: '{by}' points to unknown Thing '{ownArea}'; kept under its {overridden}.", node.Info.Id);
            }
        }
    }

    private static void DetectCycles(IReadOnlyList<ModelNode> nodes, Diagnostics diagnostics)
    {
        foreach (ModelNode node in nodes)
        {
            HashSet<ModelNode> seen = [node];
            for (ModelNode? current = node.Parent; current is not null; current = current.Parent)
            {
                if (!seen.Add(current))
                {
                    diagnostics.Error($"Containment cycle through '{node.Info.Id}'; check its relations.", node.Info.Id);
                    node.Parent = null;
                    break;
                }
            }
        }
    }

    // A parent without members of its own absorbs its main child, when the child came through a collapsible relation
    // and has no children itself: device "Ceiling Light" + entity light.ceiling → one node with the light's members.
    // The main child is the only one without an entity_category, or else the only one named exactly like the parent
    // (HA's convention for a device's main feature): "Office Switch" with switch "Office Switch" and sensor
    // "Office Switch Power" → Office.Switch.TurnOff() and Office.Switch.Power, not Office.Switch.Switch.
    // Hidden entities lose ties: a light made by "Switch as X" wins over the switch it wraps, which HA hides.
    private static void AbsorbMainChild(ModelNode node)
    {
        List<ModelNode> main = [.. node.Children.Where(c => !c.IsSecondary)];
        if (main.Count > 1)
        {
            main = [.. main.Where(c => Naming.SameName(c.Info.Name, node.Info.Name))];
        }

        if (main.Count > 1)
        {
            main = [.. main.Where(c => !c.IsHidden)];
        }

        if (main is not [{ } only]
            || only.Children.Count > 0
            || only.ParentRelation is not { } relation
            || !GenerationRules.CollapsibleRelations.Contains(relation)
            || node.Info.Properties.Count > 0
            || node.Info.Commands.Count > 0
            || node.Info.Events.Count > 0)
        {
            return;
        }

        node.Absorbed = only;
        node.Children.Remove(only);
    }

    // "Ceiling Light Temperature" under "Ceiling Light" → "Temperature"; tried against each ancestor, nearest first.
    // A Thing named exactly like its parent ("Kitchen Smoke" siren of device "Kitchen Smoke") is named by its kind
    // ("Siren"), instead of falling through to an ancestor ("Kitchen") and colliding with its siblings.
    private static string StripAncestorPrefix(ModelNode node)
    {
        if (node.Parent is { } parent && Naming.SameName(node.DisplayName, parent.DisplayName))
        {
            return node.Info.Kind.Split('.')[0];
        }

        for (ModelNode? ancestor = node.Parent; ancestor is not null; ancestor = ancestor.Parent)
        {
            string stripped = Naming.StripPrefix(node.DisplayName, ancestor.DisplayName);
            if (stripped != node.DisplayName)
            {
                return stripped;
            }
        }

        return node.DisplayName;
    }
}
