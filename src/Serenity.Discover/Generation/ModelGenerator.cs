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

        List<ModelNode> nodes = [.. discovered.SelectMany(p => p.Things.Select(t => new ModelNode(t, p.Provider)))];
        Dictionary<string, List<ModelNode>> roots = ModelTree.Build(nodes, diagnostics);

        Dictionary<string, ProviderTypes> types = discovered
            .Select(p => p.Provider)
            .Distinct(StringComparer.Ordinal)
            .ToDictionary(p => p, p => new ProviderTypes(p, diagnostics), StringComparer.Ordinal);

        Dictionary<(string Provider, string Kind), SharedClass> classes = SharedClassBuilder.Build(nodes, types, diagnostics);

        List<string> rootNames = [.. roots.Keys.Order(StringComparer.Ordinal)];
        List<GeneratedFile> files = [];
        CodeEmitter? emitter = null;

        // Emit whenever every Thing has a class, even with errors: the emitter finds name clashes and records the
        // final layout for the report. Files are only kept when there are no errors.
        if (nodes.All(n => classes.ContainsKey((n.Provider, n.Shape.Kind)) && classes.ContainsKey((n.Provider, n.Info.Kind))))
        {
            emitter = new CodeEmitter(classes, diagnostics);
            files.Add(CodeEmitter.EmitModel(rootNames));
            files.AddRange(rootNames.Select(r => emitter.EmitRoot(r, roots[r])));
            files.AddRange(types.Values.OrderBy(t => t.Provider, StringComparer.Ordinal).Select(emitter.EmitTypes));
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
            diagnostics.HasErrors ? [] : [.. files.Select(f => f.FileName)]));

        return new GenerationResult(diagnostics.HasErrors ? [] : files, diagnostics.All, summary, report);
    }

    private static int Count(IEnumerable<ModelNode> nodes) =>
        nodes.Sum(n => 1 + (n.Absorbed is null ? 0 : 1) + Count(n.Children));
}
