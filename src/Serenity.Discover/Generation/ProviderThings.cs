using Serenity.Discovery;

namespace Serenity.Discover.Generation;

/// <summary>What one provider discovered.</summary>
/// <param name="Provider">The provider name.</param>
/// <param name="Things">The discovered Things.</param>
internal sealed record ProviderThings(string Provider, IReadOnlyList<ThingInfo> Things);
