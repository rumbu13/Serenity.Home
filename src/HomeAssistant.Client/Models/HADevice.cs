using System.Text.Json.Serialization;
using HomeAssistant.Client.Serialization;

namespace HomeAssistant.Client.Models;

/// <summary>An entry of the device registry.</summary>
/// <param name="Id">The device id.</param>
/// <param name="ConfigEntryId">The primary config entry (older Home Assistant versions).</param>
/// <param name="ConfigSubentryId">The config subentry.</param>
/// <param name="ConfigEntries">All config entries that provide this device.</param>
/// <param name="ConfigEntriesSubentries">Config subentries by config entry.</param>
/// <param name="PrimaryConfigEntry">The primary config entry.</param>
/// <param name="AreaId">The area the device is in, if any.</param>
/// <param name="Name">The name given by the integration.</param>
/// <param name="NameByUser">The name set by the user, if any; takes precedence over <paramref name="Name"/>.</param>
/// <param name="Manufacturer">The manufacturer.</param>
/// <param name="Model">The model name.</param>
/// <param name="ModelId">The model identifier.</param>
/// <param name="SerialNumber">The serial number.</param>
/// <param name="HwVersion">The hardware version.</param>
/// <param name="SwVersion">The firmware or software version.</param>
/// <param name="ConfigurationUrl">A URL to configure the device, if it has one.</param>
/// <param name="Identifiers">Integration identifiers, each a <c>[domain, id]</c> pair.</param>
/// <param name="Connections">Network connections, each a <c>[type, value]</c> pair, e.g. <c>["mac", "aa:bb:cc:dd:ee:ff"]</c>.</param>
/// <param name="ViaDeviceId">The device this one connects through (e.g. a hub), if any.</param>
/// <param name="ParentDeviceId">The parent device, if any.</param>
/// <param name="EntryType"><c>service</c> for devices that represent a service rather than hardware; otherwise <see langword="null"/>.</param>
/// <param name="DisabledBy">Who disabled the device; <see langword="null"/> when enabled.</param>
/// <param name="NextNamePart">Naming hint used by newer Home Assistant versions.</param>
/// <param name="Labels">Label ids.</param>
/// <param name="CreatedAt">When the entry was created.</param>
/// <param name="ModifiedAt">When the entry was last modified.</param>
public sealed record HADevice(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("config_entry_id")] string? ConfigEntryId = null,
    [property: JsonPropertyName("config_subentry_id")] string? ConfigSubentryId = null,
    [property: JsonPropertyName("config_entries")] IReadOnlyList<string>? ConfigEntries = null,
    [property: JsonPropertyName("config_entries_subentries")] IReadOnlyDictionary<string, IReadOnlyList<string?>>? ConfigEntriesSubentries = null,
    [property: JsonPropertyName("primary_config_entry")] string? PrimaryConfigEntry = null,
    [property: JsonPropertyName("area_id")] string? AreaId = null,
    [property: JsonPropertyName("name")] string? Name = null,
    [property: JsonPropertyName("name_by_user")] string? NameByUser = null,
    [property: JsonPropertyName("manufacturer")] string? Manufacturer = null,
    [property: JsonPropertyName("model")] string? Model = null,
    [property: JsonPropertyName("model_id")] string? ModelId = null,
    [property: JsonPropertyName("serial_number")] string? SerialNumber = null,
    [property: JsonPropertyName("hw_version")] string? HwVersion = null,
    [property: JsonPropertyName("sw_version")] string? SwVersion = null,
    [property: JsonPropertyName("configuration_url")] string? ConfigurationUrl = null,
    [property: JsonPropertyName("identifiers")] IReadOnlyList<string[]>? Identifiers = null,
    [property: JsonPropertyName("connections")] IReadOnlyList<string[]>? Connections = null,
    [property: JsonPropertyName("via_device_id")] string? ViaDeviceId = null,
    [property: JsonPropertyName("parent_device_id")] string? ParentDeviceId = null,
    [property: JsonPropertyName("entry_type")] string? EntryType = null,
    [property: JsonPropertyName("disabled_by")] string? DisabledBy = null,
    [property: JsonPropertyName("next_name_part")] string? NextNamePart = null,
    [property: JsonPropertyName("labels")] IReadOnlyList<string>? Labels = null,
    [property: JsonPropertyName("created_at"), JsonConverter(typeof(HAUnixTimestampConverter))] DateTimeOffset? CreatedAt = null,
    [property: JsonPropertyName("modified_at"), JsonConverter(typeof(HAUnixTimestampConverter))] DateTimeOffset? ModifiedAt = null)
{
    /// <summary>The MAC address from <see cref="Connections"/>, if the device has one.</summary>
    [JsonIgnore]
    public string? MacAddress => Connections?.FirstOrDefault(c => c is ["mac", _])?[1];
}
