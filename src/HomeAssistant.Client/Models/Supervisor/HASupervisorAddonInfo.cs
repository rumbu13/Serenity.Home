using System.Text.Json;
using System.Text.Json.Serialization;

namespace HomeAssistant.Client.Models.Supervisor;

/// <summary>Add-on information (<c>GET /addons/self/info</c>).</summary>
/// <param name="Name">The add-on name.</param>
/// <param name="Slug">The add-on slug.</param>
/// <param name="Version">The installed version.</param>
/// <param name="VersionLatest">The latest available version.</param>
/// <param name="State">The add-on state, e.g. <c>started</c>.</param>
/// <param name="UpdateAvailable">Whether an update is available.</param>
/// <param name="Options">The add-on's configured options.</param>
public sealed record HASupervisorAddonInfo(
    [property: JsonPropertyName("name")] string? Name = null,
    [property: JsonPropertyName("slug")] string? Slug = null,
    [property: JsonPropertyName("version")] string? Version = null,
    [property: JsonPropertyName("version_latest")] string? VersionLatest = null,
    [property: JsonPropertyName("state")] string? State = null,
    [property: JsonPropertyName("update_available")] bool? UpdateAvailable = null,
    [property: JsonPropertyName("options")] JsonElement? Options = null);
