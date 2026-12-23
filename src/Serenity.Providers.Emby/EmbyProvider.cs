using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Serenity.Discovery;

namespace Serenity.Providers.Emby;

/// <summary>
/// Discovers an Emby server: the server itself (sessions, server-wide playback events), its libraries, and its
/// players (devices used recently). Sessions are a list property on the server, since they come and go.
/// </summary>
public sealed class EmbyProvider(IHttpClientFactory httpClientFactory, IOptions<EmbyOptions> options, TimeProvider timeProvider) : IProvider
{
    private const string ServerId = "emby:server";

    /// <inheritdoc/>
    public string Name => "Emby";

    /// <inheritdoc/>
    public Serenity.Description.ProviderModel Describe(IReadOnlyList<ThingInfo> things, DateTimeOffset discoveredAt) =>
        EmbyDescriber.Describe(Name, things, discoveredAt);

    /// <inheritdoc/>
    public async Task<IReadOnlyList<ThingInfo>> DiscoverAsync(CancellationToken cancellationToken)
    {
        EmbyOptions settings = options.Value;
        EmbyApi api = new(httpClientFactory, settings);

        JsonElement info = await api.GetAsync("System/Info", cancellationToken).ConfigureAwait(false);
        List<ThingInfo> things =
        [
            new ThingInfo(ServerId, Text(info, "ServerName") ?? "Emby", "emby")
            {
                Properties =
                [
                    new("Version", EmbyTypes.Text),
                    new("Sessions", EmbyTypes.Sessions),
                    new("ActiveStreams", ValueInfo.Of<int>()),
                ],
                Commands = [new("RefreshLibraries"), new("Restart")],
                Events =
                [
                    new("PlaybackStarted", EmbyTypes.Playback),
                    new("PlaybackStopped", EmbyTypes.Playback),
                    new("ItemAdded", EmbyTypes.MediaItem),
                ],
                Hints = Hints(("version", Text(info, "Version")), ("server_id", Text(info, "Id"))),
            },
        ];

        foreach (JsonElement library in Items(await api.GetAsync("Library/VirtualFolders", cancellationToken).ConfigureAwait(false)))
        {
            if (Text(library, "ItemId") is not { } id)
            {
                continue;
            }

            things.Add(new ThingInfo($"emby:library/{id}", Text(library, "Name") ?? id, "library")
            {
                Relations = [new("server", ServerId)],
                Properties = [new("ItemCount", ValueInfo.Of<int>())],
                Commands = [new("Refresh")],
                Events = [new("ItemAdded", EmbyTypes.MediaItem)],
                Hints = Hints(
                    ("collection_type", Text(library, "CollectionType")),
                    ("locations", library.TryGetProperty("Locations", out JsonElement l) && l.ValueKind == JsonValueKind.Array
                        ? string.Join(";", l.EnumerateArray().Select(p => p.GetString()))
                        : null)),
            });
        }

        // Devices with the same name are one player for automations ("Living Room TV" reinstalled, two Chrome
        // windows); commands go to whichever of them has a session.
        DateTimeOffset since = timeProvider.GetUtcNow().AddDays(-settings.PlayerActiveDays);
        IEnumerable<IGrouping<string, JsonElement>> players = Items(await api.GetAsync("Devices", cancellationToken).ConfigureAwait(false))
            .Where(d => Text(d, "Id") is not null && LastActivity(d) is { } last && last >= since)
            .GroupBy(d => SameNameKey(Text(d, "Name") ?? Text(d, "Id")!), StringComparer.Ordinal);

        foreach (IGrouping<string, JsonElement> group in players)
        {
            List<JsonElement> devices = [.. group.OrderBy(d => Text(d, "Id"), StringComparer.Ordinal)];
            things.Add(Player(devices));
        }

        return things;
    }

    private static ThingInfo Player(List<JsonElement> devices)
    {
        JsonElement latest = devices.MaxBy(LastActivity);
        string id = Text(devices[0], "Id")!;
        return new ThingInfo($"emby:player/{id}", Text(latest, "Name") ?? id, "player")
        {
            Relations = [new("server", ServerId)],
            Properties =
            [
                new("State", EmbyTypes.PlayState),
                new("NowPlaying", new ValueInfo.Nullable(EmbyTypes.MediaItem)),
                new("Position", new ValueInfo.Nullable(ValueInfo.Of<TimeSpan>())),
                new("Volume", new ValueInfo.Nullable(ValueInfo.Of<int>() with { Unit = "%", Min = 0, Max = 100 })),
                new("Muted", ValueInfo.Of<bool>()),
                new("UserName", EmbyTypes.OptionalText),
                new("LastSeen", new ValueInfo.Nullable(ValueInfo.Of<DateTimeOffset>())),
            ],
            Commands =
            [
                new("Play", new NamedValue("ItemId", EmbyTypes.Text)),
                new("Pause"),
                new("Unpause"),
                new("Stop"),
                new("Seek", new NamedValue("Position", ValueInfo.Of<TimeSpan>())),
                new("NextTrack"),
                new("PreviousTrack"),
                new("SetVolume", new NamedValue("Volume", ValueInfo.Of<int>() with { Unit = "%", Min = 0, Max = 100 })),
                new("Mute"),
                new("Unmute"),
                new("SendMessage", new NamedValue("Header", EmbyTypes.Text), new NamedValue("Text", EmbyTypes.Text),
                    new NamedValue("Timeout", new ValueInfo.Nullable(ValueInfo.Of<TimeSpan>()))),
            ],
            Events =
            [
                new("PlaybackStarted", EmbyTypes.MediaItem),
                new("PlaybackStopped", EmbyTypes.MediaItem),
                new("Paused"),
                new("Resumed"),
            ],
            Hints = Hints(
                ("device_ids", string.Join(",", devices.Select(d => Text(d, "Id")))),
                ("app", Text(latest, "AppName")),
                ("app_version", Text(latest, "AppVersion")),
                ("last_user", Text(latest, "LastUserName"))),
        };
    }

    // The way the generator will name it: letters and digits, no diacritics, ignoring case.
    private static string SameNameKey(string name) =>
        string.Concat(Diacritics.Strip(name).Where(char.IsLetterOrDigit)).ToUpperInvariant();

    private static DateTimeOffset? LastActivity(JsonElement device) =>
        Text(device, "DateLastActivity") is { } text
            && DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out DateTimeOffset value)
            ? value
            : null;

    // Emby returns lists either bare or as { Items: [...] }.
    private static List<JsonElement> Items(JsonElement result) =>
        result.ValueKind == JsonValueKind.Array ? [.. result.EnumerateArray()]
        : result.ValueKind == JsonValueKind.Object && result.TryGetProperty("Items", out JsonElement items) && items.ValueKind == JsonValueKind.Array ? [.. items.EnumerateArray()]
        : [];

    private static string? Text(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static Dictionary<string, string> Hints(params ReadOnlySpan<(string Key, string? Value)> pairs)
    {
        Dictionary<string, string> hints = new(StringComparer.Ordinal);
        foreach ((string key, string? value) in pairs)
        {
            if (!string.IsNullOrEmpty(value))
            {
                hints[key] = value;
            }
        }

        return hints;
    }
}
