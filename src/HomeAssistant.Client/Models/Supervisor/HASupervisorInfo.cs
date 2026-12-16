using System.Text.Json.Serialization;

namespace HomeAssistant.Client.Models.Supervisor;

/// <summary>Supervisor information (<c>GET /info</c>).</summary>
/// <param name="Version">The Supervisor version.</param>
/// <param name="VersionLatest">The latest available Supervisor version.</param>
/// <param name="Channel">The update channel: <c>stable</c>, <c>beta</c> or <c>dev</c>.</param>
/// <param name="Arch">The CPU architecture, e.g. <c>amd64</c>.</param>
/// <param name="Healthy">Whether the system is healthy.</param>
/// <param name="Supported">Whether the installation is supported.</param>
public sealed record HASupervisorInfo(
    [property: JsonPropertyName("version")] string? Version = null,
    [property: JsonPropertyName("version_latest")] string? VersionLatest = null,
    [property: JsonPropertyName("channel")] string? Channel = null,
    [property: JsonPropertyName("arch")] string? Arch = null,
    [property: JsonPropertyName("healthy")] bool? Healthy = null,
    [property: JsonPropertyName("supported")] bool? Supported = null);
