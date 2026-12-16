namespace Serenity.Things;

/// <summary>A relation to another Thing.</summary>
/// <param name="Name">The relation name, as the source calls it (e.g. <c>label</c>).</param>
/// <param name="Target">The id of the related Thing.</param>
public sealed record RelationDefinition(string Name, string Target);
