namespace Serenity.Discover.Generation;

/// <summary>
/// Turns what the providers discovered into C# source: a navigation tree per root over shared Thing classes per
/// (provider, kind). Interpretation (containment, roots, collapsing, names) follows <see cref="GenerationRules"/>.
/// </summary>
internal static class ModelGenerator
{
    /// <summary>Generates the model and its report. When the result has errors, it has no files, but still a report.</summary>
    /// <param name="discovered">What each provider discovered.</param>
    /// <param name="timestamp">When discovery ran, for the report.</param>
    public static GenerationResult Generate(IReadOnlyList<ProviderThings> discovered, DateTimeOffset timestamp)
    {
        Diagnostics diagnostics = new();

        // Labels (HA labels, Proxmox tags) are not Things: their names go on the Things that point to them.
        HashSet<string> labelTargets = [.. discovered.SelectMany(p => p.Things).SelectMany(t => t.Relations)
            .Where(r => GenerationRules.LabelRelations.Contains(r.Name)).Select(r => r.Target)];
        Dictionary<string, string> labelNames = discovered.SelectMany(p => p.Things)
            .Where(t => labelTargets.Contains(t.Id) || GenerationRules.LabelKinds.Contains(t.Kind))
            .GroupBy(t => t.Id, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First().Name, StringComparer.Ordinal);

        List<ModelNode> nodes = [.. discovered.SelectMany(p => p.Things
            .Where(t => !labelNames.ContainsKey(t.Id))
            .Select(t => new ModelNode(t, p.Provider)))];
        Dictionary<string, List<ModelNode>> roots = ModelTree.Build(nodes, diagnostics);

        foreach (ModelNode node in nodes)
        {
            node.Labels.AddRange(LabelsOf(node.Info, labelNames)
                .Concat(node.Absorbed is null ? [] : LabelsOf(node.Absorbed.Info, labelNames))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Order(StringComparer.OrdinalIgnoreCase));
        }

        Dictionary<string, ProviderTypes> types = discovered
            .Select(p => p.Provider)
            .Distinct(StringComparer.Ordinal)
            .ToDictionary(p => p, p => new ProviderTypes(p, diagnostics), StringComparer.Ordinal);

        Dictionary<(string Provider, string Kind), SharedClass> classes = SharedClassBuilder.Build(nodes, types, diagnostics);

        // Thing classes, records and enumerations share the provider's types namespace.
        foreach (SharedClass shared in classes.Values)
        {
            ProviderTypes providerTypes = types[shared.Provider];
            if (providerTypes.Records.ContainsKey(shared.Name) || providerTypes.Enumerations.ContainsKey(shared.Name))
            {
                diagnostics.Error(
                    $"{shared.Provider}: the class for kind '{shared.Kind}' and a record or enumeration are both named '{shared.Name}'; rename the record or enumeration in the provider.",
                    nodes.First(n => n.Provider == shared.Provider && (n.Info.Kind == shared.Kind || n.Shape.Kind == shared.Kind)).Info.Id);
            }
        }

        List<string> rootNames = [.. roots.Keys.Order(StringComparer.Ordinal)];
        List<GeneratedFile> files = [];
        CodeEmitter? emitter = null;

        // Emit whenever every Thing has a class, even with errors: the emitter finds name clashes and records the
        // final layout for the report. Files are only kept when there are no errors.
        if (nodes.All(n => classes.ContainsKey((n.Provider, n.Shape.Kind)) && classes.ContainsKey((n.Provider, n.Info.Kind))))
        {
            emitter = new CodeEmitter(classes, diagnostics);
            files.Add(CodeEmitter.EmitModel(rootNames));
            files.Add(CodeEmitter.EmitLabels(labelNames.Values));
            files.AddRange(rootNames.Select(r => emitter.EmitRoot(r, roots[r])));
            files.AddRange(types.Values.OrderBy(t => t.Provider, StringComparer.Ordinal).Select(emitter.EmitTypes));
            files.Add(IndexEmitter.Emit(emitter.Things, rootNames, diagnostics));
        }

        List<string> summary =
        [
            .. rootNames.Select(r => $"{r}: {Count(roots[r])} Things"),
            .. types.Values.Select(t =>
                $"{t.Provider}: {classes.Values.Count(c => c.Provider == t.Provider)} Thing classes, {t.Enumerations.Count} enumerations, {t.Records.Count} records"),
        ];

        string report = HtmlReport.Build(new ReportInput(
            timestamp,
            discovered,
            nodes,
            rootNames,
            roots,
            emitter?.Layout,
            classes,
            types,
            diagnostics.All,
            diagnostics.HasErrors ? [] : [.. files.Select(f => f.FileName)],
            [.. labelNames.Values.Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase)]));

        return new GenerationResult(diagnostics.HasErrors ? [] : files, diagnostics.All, summary, report);
    }

    private static IEnumerable<string> LabelsOf(Serenity.Discovery.ThingInfo thing, Dictionary<string, string> labelNames) =>
        thing.Relations
            .Where(r => GenerationRules.LabelRelations.Contains(r.Name) && labelNames.ContainsKey(r.Target))
            .Select(r => labelNames[r.Target]);

    private static int Count(IEnumerable<ModelNode> nodes) =>
        nodes.Sum(n => 1 + (n.Absorbed is null ? 0 : 1) + Count(n.Children));
}
