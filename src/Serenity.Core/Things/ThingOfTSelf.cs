namespace Serenity.Things;

/// <summary>
/// Base of every generated Thing class. <typeparamref name="TSelf"/> is the generated class itself, so typed handlers
/// (added with automation) receive the concrete type without casts.
/// </summary>
/// <typeparam name="TSelf">The deriving class.</typeparam>
public abstract class Thing<TSelf> : Thing
    where TSelf : Thing<TSelf>
{
    /// <summary>Creates the Thing and registers it.</summary>
    /// <param name="registry">The registry this Thing belongs to.</param>
    /// <param name="definition">Identity and relations, as discovered.</param>
    protected Thing(ThingRegistry registry, ThingDefinition definition)
        : base(registry, definition)
    {
    }
}
