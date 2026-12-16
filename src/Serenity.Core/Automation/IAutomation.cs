namespace Serenity.Automation;

/// <summary>
/// An automation. Implementations take what they need (usually the generated <c>SerenityModel</c>) in their
/// constructor and subscribe in <see cref="Start"/>, which runs once when the runtime starts.
/// </summary>
public interface IAutomation
{
    /// <summary>Subscribes the automation's triggers.</summary>
    void Start();
}
