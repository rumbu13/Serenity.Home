namespace Serenity.Discover.Generation;

/// <summary>A warning or error, with the Things it is about (shown as links in the report).</summary>
/// <param name="IsError">Whether this blocks generation.</param>
/// <param name="Message">What is wrong and what to do.</param>
/// <param name="ThingIds">The Things involved.</param>
internal sealed record Diagnostic(bool IsError, string Message, IReadOnlyList<string> ThingIds);
