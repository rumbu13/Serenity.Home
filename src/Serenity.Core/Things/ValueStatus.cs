namespace Serenity.Things;

/// <summary>Whether a property's value is known. The same for every source.</summary>
public enum ValueStatus
{
    /// <summary>No value yet: just started, or the source reported none (HA <c>unknown</c>).</summary>
    Unknown,

    /// <summary>The value is current.</summary>
    Available,

    /// <summary>The source can't reach the Thing, or the connection to the source is lost.</summary>
    Unavailable,
}
