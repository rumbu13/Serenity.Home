namespace Serenity.Discovery;

/// <summary>A data source. Discovery only for now; runtime and commands come with automation.</summary>
public interface IProvider
{
    /// <summary>Describes everything the source exposes.</summary>
    Task<IReadOnlyList<ThingInfo>> DiscoverAsync(CancellationToken cancellationToken);
}
