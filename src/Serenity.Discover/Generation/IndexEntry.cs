namespace Serenity.Discover.Generation;

/// <summary>A Thing as generated: where it is reached from the model and its C# type, for the flat indexes.</summary>
/// <param name="Node">The Thing.</param>
/// <param name="Path">The access path from the model, e.g. <c>House.UpperFloor.Office.Switch</c>.</param>
/// <param name="Type">The fully qualified generated type.</param>
internal sealed record IndexEntry(ModelNode Node, string Path, string Type);
