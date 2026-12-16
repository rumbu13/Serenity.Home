using System.Text.Json.Serialization;

namespace HomeAssistant.Client.Models;

/// <summary>The Home Assistant configuration.</summary>
/// <param name="Latitude">Home latitude.</param>
/// <param name="Longitude">Home longitude.</param>
/// <param name="Elevation">Home elevation in meters.</param>
/// <param name="LocationName">The name of the home.</param>
/// <param name="TimeZone">The IANA time zone, e.g. <c>Europe/Bucharest</c>.</param>
/// <param name="UnitSystem">The configured units.</param>
/// <param name="Components">Loaded integrations and platforms.</param>
/// <param name="Version">The Home Assistant version.</param>
/// <param name="ConfigDir">The configuration directory.</param>
/// <param name="AllowlistExternalDirs">Directories Home Assistant may read from.</param>
/// <param name="AllowlistExternalUrls">URLs Home Assistant may fetch from.</param>
/// <param name="Country">The country code, e.g. <c>RO</c>.</param>
/// <param name="Currency">The currency code, e.g. <c>RON</c>.</param>
/// <param name="Language">The language code, e.g. <c>en</c>.</param>
/// <param name="State">The core state, e.g. <c>RUNNING</c>.</param>
/// <param name="ExternalUrl">The URL Home Assistant is reachable at from outside, if set.</param>
/// <param name="InternalUrl">The URL Home Assistant is reachable at on the local network, if set.</param>
/// <param name="SafeMode">Whether Home Assistant runs in safe mode.</param>
public sealed record HAConfig(
    [property: JsonPropertyName("latitude")] double Latitude,
    [property: JsonPropertyName("longitude")] double Longitude,
    [property: JsonPropertyName("elevation")] double Elevation,
    [property: JsonPropertyName("location_name")] string LocationName,
    [property: JsonPropertyName("time_zone")] string TimeZone,
    [property: JsonPropertyName("unit_system")] HAUnitSystem UnitSystem,
    [property: JsonPropertyName("components")] IReadOnlyList<string> Components,
    [property: JsonPropertyName("version")] string Version,
    [property: JsonPropertyName("config_dir")] string? ConfigDir = null,
    [property: JsonPropertyName("allowlist_external_dirs")] IReadOnlyList<string>? AllowlistExternalDirs = null,
    [property: JsonPropertyName("allowlist_external_urls")] IReadOnlyList<string>? AllowlistExternalUrls = null,
    [property: JsonPropertyName("country")] string? Country = null,
    [property: JsonPropertyName("currency")] string? Currency = null,
    [property: JsonPropertyName("language")] string? Language = null,
    [property: JsonPropertyName("state")] string? State = null,
    [property: JsonPropertyName("external_url")] string? ExternalUrl = null,
    [property: JsonPropertyName("internal_url")] string? InternalUrl = null,
    [property: JsonPropertyName("safe_mode")] bool SafeMode = false);
