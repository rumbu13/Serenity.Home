using System.Text.Json;
using System.Text.Json.Serialization;
using HomeAssistant.Client.Serialization;

namespace HomeAssistant.Client.Models;

/// <summary>An entry of the entity registry: how an entity is configured, not its state.</summary>
/// <param name="EntityId">The entity id, e.g. <c>light.kitchen</c>.</param>
/// <param name="Id">The registry entry id.</param>
/// <param name="UniqueId">The integration's unique id for the entity.</param>
/// <param name="Platform">The integration that provides the entity, e.g. <c>hue</c>.</param>
/// <param name="ConfigEntryId">The config entry the entity belongs to.</param>
/// <param name="ConfigSubentryId">The config subentry the entity belongs to.</param>
/// <param name="DeviceId">The device the entity belongs to, if any.</param>
/// <param name="AreaId">The area set on the entity itself; when <see langword="null"/> the entity is in its device's area.</param>
/// <param name="Name">The name set by the user, if any.</param>
/// <param name="OriginalName">The name given by the integration.</param>
/// <param name="NextNamePart">Naming hint used by newer Home Assistant versions.</param>
/// <param name="TranslationKey">The integration's translation key for the name.</param>
/// <param name="Icon">The icon set by the user, if any.</param>
/// <param name="OriginalIcon">The icon given by the integration.</param>
/// <param name="DeviceClass">The device class set by the user, if any.</param>
/// <param name="OriginalDeviceClass">The device class given by the integration.</param>
/// <param name="EntityCategory"><c>config</c> or <c>diagnostic</c> for secondary entities; <see langword="null"/> for primary ones.</param>
/// <param name="DisabledBy">Who disabled the entity (<c>user</c>, <c>integration</c>, ...); <see langword="null"/> when enabled.</param>
/// <param name="HiddenBy">Who hid the entity; <see langword="null"/> when visible.</param>
/// <param name="Aliases">Voice assistant aliases.</param>
/// <param name="Labels">Label ids.</param>
/// <param name="Categories">Category ids by scope.</param>
/// <param name="Capabilities">Static capabilities, e.g. <c>min</c>, <c>max</c>, <c>options</c>, <c>supported_color_modes</c>.</param>
/// <param name="Options">Per-integration options.</param>
/// <param name="CreatedAt">When the entry was created.</param>
/// <param name="ModifiedAt">When the entry was last modified.</param>
public sealed record HAEntity(
    [property: JsonPropertyName("entity_id")] string EntityId,
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("unique_id")] string UniqueId,
    [property: JsonPropertyName("platform")] string Platform,
    [property: JsonPropertyName("config_entry_id")] string? ConfigEntryId = null,
    [property: JsonPropertyName("config_subentry_id")] string? ConfigSubentryId = null,
    [property: JsonPropertyName("device_id")] string? DeviceId = null,
    [property: JsonPropertyName("area_id")] string? AreaId = null,
    [property: JsonPropertyName("name")] string? Name = null,
    [property: JsonPropertyName("original_name")] string? OriginalName = null,
    [property: JsonPropertyName("next_name_part")] string? NextNamePart = null,
    [property: JsonPropertyName("translation_key")] string? TranslationKey = null,
    [property: JsonPropertyName("icon")] string? Icon = null,
    [property: JsonPropertyName("original_icon")] string? OriginalIcon = null,
    [property: JsonPropertyName("device_class")] string? DeviceClass = null,
    [property: JsonPropertyName("original_device_class")] string? OriginalDeviceClass = null,
    [property: JsonPropertyName("entity_category")] string? EntityCategory = null,
    [property: JsonPropertyName("disabled_by")] string? DisabledBy = null,
    [property: JsonPropertyName("hidden_by")] string? HiddenBy = null,
    [property: JsonPropertyName("aliases")] IReadOnlyList<string?>? Aliases = null,
    [property: JsonPropertyName("labels")] IReadOnlyList<string>? Labels = null,
    [property: JsonPropertyName("categories")] IReadOnlyDictionary<string, string>? Categories = null,
    [property: JsonPropertyName("capabilities")] JsonElement? Capabilities = null,
    [property: JsonPropertyName("options")] IReadOnlyDictionary<string, JsonElement>? Options = null,
    [property: JsonPropertyName("created_at"), JsonConverter(typeof(HAUnixTimestampConverter))] DateTimeOffset? CreatedAt = null,
    [property: JsonPropertyName("modified_at"), JsonConverter(typeof(HAUnixTimestampConverter))] DateTimeOffset? ModifiedAt = null);
