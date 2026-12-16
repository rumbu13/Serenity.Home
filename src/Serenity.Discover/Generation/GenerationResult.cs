namespace Serenity.Discover.Generation;

/// <summary>The outcome of a generation run. When <see cref="Errors"/> is not empty, no file should be written.</summary>
/// <param name="Files">The generated files.</param>
/// <param name="Warnings">Things worth a look that don't stop generation.</param>
/// <param name="Errors">Problems that must be fixed, usually in the source (names) or the provider (kinds).</param>
/// <param name="Summary">One line per root and type file, for the report.</param>
internal sealed record GenerationResult(
    IReadOnlyList<GeneratedFile> Files,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<string> Errors,
    IReadOnlyList<string> Summary);
