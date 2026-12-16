namespace Serenity.Discover.Generation;

/// <summary>Where a value type is used: a Thing and one of its members. For error messages.</summary>
/// <param name="ThingId">The Thing.</param>
/// <param name="Member">The member, e.g. a property or <c>Command(parameter)</c>.</param>
internal readonly record struct Usage(string ThingId, string Member)
{
    public override string ToString() => $"{ThingId}.{Member}";
}
