using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Serenity.Discovery;
using Serenity.Runtime;

namespace Serenity.Providers.Emby;

/// <summary>
/// Keeps Emby Things current by polling sessions; playback events come from comparing sessions between polls
/// (a new item: <c>PlaybackStarted</c>, gone or replaced: <c>PlaybackStopped</c>, the pause flag: <c>Paused</c>/<c>Resumed</c>).
/// Library counts and new items (<c>ItemAdded</c>) are read about once a minute. Commands go to the player's session.
/// </summary>
public sealed class EmbyConnector : PollingConnector
{
    private const string ServerId = "emby:server";
    private const int SlowEvery = 12;
    private const string MediaTypes = "Movie,Episode,Audio,MusicVideo,Video";

    private readonly EmbyOptions _options;
    private readonly EmbyApi _api;
    private readonly Dictionary<string, Playing> _playing = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _sessions = new(StringComparer.Ordinal); // player Thing id → session id
    private readonly Lock _lock = new();
    private DateTimeOffset? _newestItem;
    private int _polls;

    /// <summary>Creates the connector.</summary>
    /// <param name="provider">Discovery, run once at start.</param>
    /// <param name="httpClientFactory">HTTP clients.</param>
    /// <param name="options">The server.</param>
    /// <param name="logger">Logging.</param>
    public EmbyConnector(EmbyProvider provider, IHttpClientFactory httpClientFactory, IOptions<EmbyOptions> options, ILogger<EmbyConnector> logger)
        : base(provider, logger)
    {
        ArgumentNullException.ThrowIfNull(options);
        _options = options.Value;
        _api = new EmbyApi(httpClientFactory, _options);
    }

    /// <inheritdoc/>
    protected override string IdPrefix => "emby:";

    /// <inheritdoc/>
    protected override TimeSpan Interval => _options.PollInterval;

    /// <inheritdoc/>
    protected override async Task PollAsync(IThingSink sink, CancellationToken cancellationToken)
    {
        bool slow = _polls++ % SlowEvery == 0;
        if (slow)
        {
            JsonElement info = await _api.GetAsync("System/Info", cancellationToken).ConfigureAwait(false);
            sink.Report(ServerId, [Values.Of("Version", info.Text("Version") ?? string.Empty)]);
            await PollLibrariesAsync(sink, cancellationToken).ConfigureAwait(false);
        }

        JsonElement sessions = await _api.GetAsync("Sessions", cancellationToken).ConfigureAwait(false);
        List<JsonElement> list = sessions.ValueKind == JsonValueKind.Array ? [.. sessions.EnumerateArray()] : [];
        PollPlayers(sink, list);

        var all = list.Select(s => new
        {
            Id = s.Text("Id") ?? string.Empty,
            Player = s.Text("DeviceName") ?? string.Empty,
            Client = s.Text("Client"),
            UserName = s.Text("UserName"),
            State = State(s),
            NowPlaying = Item(s),
        }).ToList();
        sink.Report(ServerId, [Values.Of("Sessions", Values.Json(all)), Values.Of("ActiveStreams", all.Count(s => s.NowPlaying is not null))]);
    }

    /// <inheritdoc/>
    public override Task ExecuteAsync(string thingId, string command, IReadOnlyList<object?> arguments, CancellationToken cancellationToken)
    {
        if (thingId == ServerId)
        {
            return command switch
            {
                "RefreshLibraries" => _api.PostAsync("Library/Refresh", null, cancellationToken),
                "Restart" => _api.PostAsync("System/Restart", null, cancellationToken),
                _ => throw Unknown(thingId, command),
            };
        }

        if (thingId.StartsWith("emby:library/", StringComparison.Ordinal))
        {
            return command == "Refresh"
                ? _api.PostAsync($"Items/{thingId["emby:library/".Length..]}/Refresh?Recursive=true", null, cancellationToken)
                : throw Unknown(thingId, command);
        }

        string session;
        lock (_lock)
        {
            if (!_sessions.TryGetValue(thingId, out session!))
            {
                throw new InvalidOperationException($"{thingId} has no open Emby session (the app isn't running).");
            }
        }

        string s = $"Sessions/{session}";
        return command switch
        {
            "Play" => _api.PostAsync($"{s}/Playing?PlayCommand=PlayNow&ItemIds={Uri.EscapeDataString(Argument(arguments, 0) as string ?? string.Empty)}", null, cancellationToken),
            "Pause" or "Unpause" or "Stop" or "NextTrack" or "PreviousTrack" => _api.PostAsync($"{s}/Playing/{command}", null, cancellationToken),
            "Seek" => _api.PostAsync($"{s}/Playing/Seek?SeekPositionTicks={(Argument(arguments, 0) is TimeSpan at ? at.Ticks : 0).ToString(CultureInfo.InvariantCulture)}", null, cancellationToken),
            "SetVolume" => _api.PostAsync($"{s}/Command", new { Name = "SetVolume", Arguments = new { Volume = Convert.ToString(Argument(arguments, 0), CultureInfo.InvariantCulture) } }, cancellationToken),
            "Mute" or "Unmute" => _api.PostAsync($"{s}/Command/{command}", null, cancellationToken),
            "SendMessage" => _api.PostAsync(
                $"{s}/Message?Header={Uri.EscapeDataString(Argument(arguments, 0) as string ?? string.Empty)}&Text={Uri.EscapeDataString(Argument(arguments, 1) as string ?? string.Empty)}"
                    + (Argument(arguments, 2) is TimeSpan timeout ? $"&TimeoutMs={((long)timeout.TotalMilliseconds).ToString(CultureInfo.InvariantCulture)}" : string.Empty),
                null,
                cancellationToken),
            _ => throw Unknown(thingId, command),
        };
    }

    private void PollPlayers(IThingSink sink, List<JsonElement> sessions)
    {
        foreach (ThingInfo player in Things.Values.Where(t => t.Kind == "player"))
        {
            string[] devices = player.Hints.GetValueOrDefault("device_ids")?.Split(',') ?? [];

            // Several devices can share a name; the one playing, else the most recent, speaks for the player.
            JsonElement session = sessions
                .Where(s => s.Text("DeviceId") is { } d && devices.Contains(d))
                .OrderByDescending(s => s.TryGetProperty("NowPlayingItem", out _))
                .ThenByDescending(s => s.Text("LastActivityDate"))
                .FirstOrDefault();

            lock (_lock)
            {
                if (session.ValueKind == JsonValueKind.Object && session.Text("Id") is { } sessionId)
                {
                    _sessions[player.Id] = sessionId;
                }
                else
                {
                    _sessions.Remove(player.Id);
                }
            }

            JsonElement play = session.ValueKind == JsonValueKind.Object && session.TryGetProperty("PlayState", out JsonElement p) ? p : default;
            object? item = Item(session);
            string state = session.ValueKind == JsonValueKind.Object ? State(session) : "Idle";

            sink.Report(player.Id,
            [
                Values.Of("State", state),
                Values.Of("NowPlaying", item is null ? null : Values.Json(item)),
                Values.Of("Position", item is not null && play.Number("PositionTicks") is { } ticks ? TimeSpan.FromTicks((long)ticks) : null),
                Values.Of("Volume", play.Number("VolumeLevel") is { } volume ? (int)volume : null),
                Values.Of("Muted", play.Flag("IsMuted") ?? false),
                Values.Of("UserName", session.Text("UserName")),
                Values.Of("LastSeen", session.Text("LastActivityDate") is { } seen && DateTimeOffset.TryParse(seen, CultureInfo.InvariantCulture, out DateTimeOffset at) ? at : null),
            ]);

            RaisePlaybackEvents(sink, player.Id, session, item, state);
        }
    }

    private void RaisePlaybackEvents(IThingSink sink, string playerId, JsonElement session, object? item, string state)
    {
        string? itemId = session.ValueKind == JsonValueKind.Object && session.TryGetProperty("NowPlayingItem", out JsonElement now) ? now.Text("Id") : null;
        Playing current = new(itemId, item, state == "Paused");
        Playing previous;
        bool first;
        lock (_lock)
        {
            first = !_playing.TryGetValue(playerId, out previous);
            _playing[playerId] = current;
        }

        if (first)
        {
            return; // what was already playing at startup isn't a new event
        }

        string player = Things[playerId].Name;
        string? user = session.Text("UserName");
        if (previous.ItemId is not null && previous.ItemId != current.ItemId)
        {
            JsonElement stopped = Values.Json(previous.Item!);
            sink.Raise(playerId, "PlaybackStopped", stopped);
            sink.Raise(ServerId, "PlaybackStopped", Values.Json(new { Player = player, UserName = user, Item = previous.Item }));
        }

        if (current.ItemId is not null && previous.ItemId != current.ItemId)
        {
            sink.Raise(playerId, "PlaybackStarted", Values.Json(current.Item!));
            sink.Raise(ServerId, "PlaybackStarted", Values.Json(new { Player = player, UserName = user, Item = current.Item }));
        }
        else if (current.ItemId is not null && previous.ItemId == current.ItemId && previous.Paused != current.Paused)
        {
            sink.Raise(playerId, current.Paused ? "Paused" : "Resumed");
        }
    }

    private async Task PollLibrariesAsync(IThingSink sink, CancellationToken cancellationToken)
    {
        foreach (ThingInfo library in Things.Values.Where(t => t.Kind == "library"))
        {
            string id = library.Id["emby:library/".Length..];
            JsonElement counts = await _api.GetAsync($"Items?ParentId={id}&Recursive=true&IsFolder=false&Limit=0", cancellationToken).ConfigureAwait(false);
            sink.Report(library.Id, [Values.Of("ItemCount", (int)(counts.Number("TotalRecordCount") ?? 0))]);
        }

        JsonElement latest = await _api.GetAsync(
            $"Items?Recursive=true&SortBy=DateCreated&SortOrder=Descending&Limit=20&IncludeItemTypes={MediaTypes}&Fields=DateCreated,ProductionYear",
            cancellationToken).ConfigureAwait(false);
        List<JsonElement> items = latest.TryGetProperty("Items", out JsonElement list) && list.ValueKind == JsonValueKind.Array ? [.. list.EnumerateArray()] : [];
        DateTimeOffset? newest = items
            .Select(i => i.Text("DateCreated") is { } d && DateTimeOffset.TryParse(d, CultureInfo.InvariantCulture, out DateTimeOffset t) ? t : (DateTimeOffset?)null)
            .Max();

        if (_newestItem is { } since)
        {
            foreach (JsonElement added in items.Where(i => i.Text("DateCreated") is { } d && DateTimeOffset.TryParse(d, CultureInfo.InvariantCulture, out DateTimeOffset t) && t > since).Reverse())
            {
                sink.Raise(ServerId, "ItemAdded", Values.Json(MediaItem(added)));
            }
        }

        _newestItem = newest ?? _newestItem;
    }

    private static string State(JsonElement session) =>
        !session.TryGetProperty("NowPlayingItem", out _) ? "Idle"
        : session.TryGetProperty("PlayState", out JsonElement play) && play.Flag("IsPaused") == true ? "Paused"
        : "Playing";

    private static object? Item(JsonElement session) =>
        session.ValueKind == JsonValueKind.Object && session.TryGetProperty("NowPlayingItem", out JsonElement item) ? MediaItem(item) : null;

    private static object MediaItem(JsonElement item) => new
    {
        Id = item.Text("Id") ?? string.Empty,
        Name = item.Text("Name") ?? string.Empty,
        Type = item.Text("Type") ?? string.Empty,
        SeriesName = item.Text("SeriesName"),
        SeasonNumber = item.Number("ParentIndexNumber") is { } season ? (int)season : (int?)null,
        EpisodeNumber = item.Number("IndexNumber") is { } episode ? (int)episode : (int?)null,
        Year = item.Number("ProductionYear") is { } year ? (int)year : (int?)null,
        RunTime = item.Number("RunTimeTicks") is { } ticks ? TimeSpan.FromTicks((long)ticks) : (TimeSpan?)null,
    };

    private static InvalidOperationException Unknown(string thingId, string command) => new($"{thingId} has no command {command}.");

    private readonly record struct Playing(string? ItemId, object? Item, bool Paused);
}
