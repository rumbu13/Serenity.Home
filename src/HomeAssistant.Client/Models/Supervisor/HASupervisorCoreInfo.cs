using System.Text.Json.Serialization;

namespace HomeAssistant.Client.Models.Supervisor;

/// <summary>Home Assistant Core information (<c>GET /core/info</c>).</summary>
/// <param name="Version">The installed Core version.</param>
/// <param name="VersionLatest">The latest available Core version.</param>
/// <param name="UpdateAvailable">Whether an update is available.</param>
/// <param name="State">The Core state, e.g. <c>running</c>.</param>
/// <param name="Image">The container image.</param>
public sealed record HASupervisorCoreInfo(
    [property: JsonPropertyName("version")] string? Version = null,
    [property: JsonPropertyName("version_latest")] string? VersionLatest = null,
    [property: JsonPropertyName("update_available")] bool? UpdateAvailable = null,
    [property: JsonPropertyName("state")] string? State = null,
    [property: JsonPropertyName("image")] string? Image = null);
