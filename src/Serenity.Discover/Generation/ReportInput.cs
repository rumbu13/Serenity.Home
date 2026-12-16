namespace Serenity.Discover.Generation;

/// <summary>Everything the HTML report shows.</summary>
/// <param name="Timestamp">When discovery ran.</param>
/// <param name="Discovered">What each provider reported.</param>
/// <param name="Nodes">Every Thing, placed.</param>
/// <param name="RootNames">The roots, in order.</param>
/// <param name="Roots">The Things directly under each root.</param>
/// <param name="Layout">The final generated members per code path; <see langword="null"/> when code could not be emitted.</param>
/// <param name="Classes">The shared classes.</param>
/// <param name="Types">Enumerations and records per provider.</param>
/// <param name="Diagnostics">Warnings and errors.</param>
/// <param name="Files">The files written; empty when there are errors.</param>
/// <param name="Labels">Every label name.</param>
internal sealed record ReportInput(
    DateTimeOffset Timestamp,
    IReadOnlyList<ProviderThings> Discovered,
    IReadOnlyList<ModelNode> Nodes,
    IReadOnlyList<string> RootNames,
    IReadOnlyDictionary<string, List<ModelNode>> Roots,
    IReadOnlyDictionary<string, List<ContainerMember>>? Layout,
    IReadOnlyDictionary<(string Provider, string Kind), SharedClass> Classes,
    IReadOnlyDictionary<string, ProviderTypes> Types,
    IReadOnlyList<Diagnostic> Diagnostics,
    IReadOnlyList<string> Files,
    IReadOnlyList<string> Labels);
