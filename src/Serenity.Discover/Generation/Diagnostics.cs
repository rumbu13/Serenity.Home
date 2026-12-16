namespace Serenity.Discover.Generation;

/// <summary>Collects warnings and errors during a run, so all problems are reported at once.</summary>
internal sealed class Diagnostics
{
    public List<string> Warnings { get; } = [];

    public List<string> Errors { get; } = [];

    public void Warn(string message) => Warnings.Add(message);

    public void Error(string message) => Errors.Add(message);
}
