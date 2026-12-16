namespace Serenity.Automation;

/// <summary>What happens when a trigger fires while its previous run is still going (as in HA).</summary>
public enum RunMode
{
    /// <summary>Cancel the running action and start again (default; makes <c>for</c> delays work naturally).</summary>
    Restart,

    /// <summary>Ignore the trigger while an action is running (HA's <c>single</c>).</summary>
    Ignore,

    /// <summary>Run every trigger at the same time.</summary>
    Parallel,
}
