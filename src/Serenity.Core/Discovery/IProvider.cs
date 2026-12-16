namespace Serenity.Discovery;

/// <summary>A data source. Discovery only for now; runtime and commands come with automation.</summary>
public interface IProvider
{
    /// <summary>
    /// The provider name, e.g. <c>HomeAssistant</c>. The generator uses it for the namespace of the provider's generated
    /// types and as the root for Things whose kind has no root.
    /// </summary>
    string Name { get; }

    /// <summary>Describes everything the source exposes.</summary>
    Task<IReadOnlyList<ThingInfo>> DiscoverAsync(CancellationToken cancellationToken);
}
