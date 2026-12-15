namespace Serenity.Discovery;

/// <summary>A relation to another thing, named in the source's own words (e.g. <c>in</c>, <c>on</c>).</summary>
/// <param name="Name">Free-text relation name.</param>
/// <param name="Target">The <see cref="ThingInfo.Id"/> of the related thing.</param>
public sealed record RelationInfo(string Name, string Target);
