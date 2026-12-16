using System.Text.Json.Serialization;

namespace HomeAssistant.Client.Models;

/// <summary>An integration config entry.</summary>
/// <param name="EntryId">The config entry id.</param>
/// <param name="Domain">The integration domain, e.g. <c>hue</c>.</param>
/// <param name="Title">The entry title.</param>
/// <param name="Source">How the entry was created, e.g. <c>user</c>, <c>zeroconf</c>.</param>
/// <param name="State">The entry state, e.g. <c>loaded</c>, <c>setup_error</c>, <c>not_loaded</c>.</param>
/// <param name="DisabledBy">Who disabled the entry; <see langword="null"/> when enabled.</param>
/// <param name="Reason">Why the entry is in its state, when it failed.</param>
/// <param name="SupportsOptions">Whether the entry has options.</param>
/// <param name="SupportsReconfigure">Whether the entry can be reconfigured.</param>
/// <param name="SupportsReauth">Whether the entry supports re-authentication.</param>
/// <param name="PrefDisableNewEntities">Whether new entities are added disabled.</param>
/// <param name="PrefDisablePolling">Whether polling is disabled.</param>
public sealed record HAIntegration(
    [property: JsonPropertyName("entry_id")] string EntryId,
    [property: JsonPropertyName("domain")] string Domain,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("source")] string Source,
    [property: JsonPropertyName("state")] string State,
    [property: JsonPropertyName("disabled_by")] string? DisabledBy = null,
    [property: JsonPropertyName("reason")] string? Reason = null,
    [property: JsonPropertyName("supports_options")] bool SupportsOptions = false,
    [property: JsonPropertyName("supports_reconfigure")] bool SupportsReconfigure = false,
    [property: JsonPropertyName("supports_reauth")] bool SupportsReauth = false,
    [property: JsonPropertyName("pref_disable_new_entities")] bool PrefDisableNewEntities = false,
    [property: JsonPropertyName("pref_disable_polling")] bool PrefDisablePolling = false);
