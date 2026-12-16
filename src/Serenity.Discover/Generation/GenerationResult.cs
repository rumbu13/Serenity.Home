namespace Serenity.Discover.Generation;

/// <summary>The outcome of a generation run. When there are errors, <see cref="Files"/> is empty; the report is always there.</summary>
/// <param name="Files">The generated source files.</param>
/// <param name="Diagnostics">Warnings and errors, with the Things they are about.</param>
/// <param name="Summary">One line per root and provider, for the console.</param>
/// <param name="Report">A self-contained HTML report of what was generated and what is wrong.</param>
internal sealed record GenerationResult(
    IReadOnlyList<GeneratedFile> Files,
    IReadOnlyList<Diagnostic> Diagnostics,
    IReadOnlyList<string> Summary,
    string Report)
{
    public IEnumerable<Diagnostic> Errors => Diagnostics.Where(d => d.IsError);

    public IEnumerable<Diagnostic> Warnings => Diagnostics.Where(d => !d.IsError);

    public bool HasErrors => Diagnostics.Any(d => d.IsError);
}
