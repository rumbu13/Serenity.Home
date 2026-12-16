namespace Serenity.Things;

/// <summary>The identity, relations and labels of a Thing, as discovered. Generated code creates these.</summary>
/// <param name="Id">The source id.</param>
/// <param name="Name">The display name.</param>
/// <param name="Kind">The kind.</param>
/// <param name="Relations">Relations to other Things.</param>
/// <param name="Labels">Label (or tag) names, e.g. a battery type.</param>
public sealed record ThingDefinition(string Id, string Name, string Kind, IReadOnlyList<RelationDefinition> Relations, IReadOnlyList<string> Labels);
