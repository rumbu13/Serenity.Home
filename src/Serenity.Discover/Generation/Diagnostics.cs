namespace Serenity.Discover.Generation;

/// <summary>Collects warnings and errors during a run, so all problems are reported at once.</summary>
internal sealed class Diagnostics
{
    public List<Diagnostic> All { get; } = [];

    public IEnumerable<Diagnostic> Errors => All.Where(d => d.IsError);

    public IEnumerable<Diagnostic> Warnings => All.Where(d => !d.IsError);

    public bool HasErrors => All.Any(d => d.IsError);

    public void Warn(string message, params IReadOnlyList<string> thingIds) => All.Add(new Diagnostic(false, message, thingIds));

    public void Error(string message, params IReadOnlyList<string> thingIds) => All.Add(new Diagnostic(true, message, thingIds));
}
