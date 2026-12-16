namespace Serenity.Things;

/// <summary>The identity and relations of a Thing, as discovered. Generated code creates these.</summary>
/// <param name="Id">The source id.</param>
/// <param name="Name">The display name.</param>
/// <param name="Kind">The kind.</param>
/// <param name="Relations">Relations to other Things.</param>
public sealed record ThingDefinition(string Id, string Name, string Kind, IReadOnlyList<RelationDefinition> Relations);
