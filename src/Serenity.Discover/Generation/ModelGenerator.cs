namespace Serenity.Discover.Generation;

/// <summary>
/// Turns what the providers discovered into C# source: a navigation tree per root over shared Thing classes per
/// (provider, kind). Interpretation (containment, roots, collapsing, names) follows <see cref="GenerationRules"/>.
/// </summary>
internal static class ModelGenerator
{
    /// <summary>Generates the model. When the result has errors, it has no files.</summary>
    /// <param name="discovered">What each provider discovered.</param>
    public static GenerationResult Generate(IReadOnlyList<ProviderThings> discovered)
    {
        Diagnostics diagnostics = new();

        List<ModelNode> nodes = [.. discovered.SelectMany(p => p.Things.Select(t => new ModelNode(t, p.Provider)))];
        Dictionary<string, List<ModelNode>> roots = ModelTree.Build(nodes, diagnostics);

        Dictionary<string, ProviderTypes> types = discovered
            .Select(p => p.Provider)
            .Distinct(StringComparer.Ordinal)
            .ToDictionary(p => p, p => new ProviderTypes(p, diagnostics), StringComparer.Ordinal);

        Dictionary<(string Provider, string Kind), SharedClass> classes = SharedClassBuilder.Build(nodes, types, diagnostics);

        if (diagnostics.Errors.Count > 0)
        {
            return new GenerationResult([], diagnostics.Warnings, diagnostics.Errors, []);
        }

        CodeEmitter emitter = new(classes, diagnostics);
        List<string> rootNames = [.. roots.Keys.Order(StringComparer.Ordinal)];

        List<GeneratedFile> files = [CodeEmitter.EmitModel(rootNames)];
        files.AddRange(rootNames.Select(r => emitter.EmitRoot(r, roots[r])));
        files.AddRange(types.Values.OrderBy(t => t.Provider, StringComparer.Ordinal).Select(emitter.EmitTypes));

        if (diagnostics.Errors.Count > 0)
        {
            return new GenerationResult([], diagnostics.Warnings, diagnostics.Errors, []);
        }

        List<string> summary =
        [
            .. rootNames.Select(r => $"{r}: {Count(roots[r])} Things"),
            .. types.Values.Select(t =>
                $"{t.Provider}: {classes.Values.Count(c => c.Provider == t.Provider)} Thing classes, {t.Enumerations.Count} enumerations, {t.Records.Count} records"),
        ];

        return new GenerationResult(files, diagnostics.Warnings, [], summary);
    }

    private static int Count(IEnumerable<ModelNode> nodes) =>
        nodes.Sum(n => 1 + (n.Absorbed is null ? 0 : 1) + Count(n.Children));
}
