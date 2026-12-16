using Serenity.Discovery;

namespace Serenity.Providers.Emby;

/// <summary>Value types used by the Emby provider.</summary>
internal static class EmbyTypes
{
    public static ValueInfo Text { get; } = ValueInfo.Of<string>();

    public static ValueInfo OptionalText { get; } = new ValueInfo.Nullable(Text);

    /// <summary>What is or was playing.</summary>
    public static ValueInfo.Record MediaItem { get; } = new(
        "MediaItem",
        [
            new NamedValue("Id", Text),
            new NamedValue("Name", Text),
            new NamedValue("Type", Text),
            new NamedValue("SeriesName", OptionalText),
            new NamedValue("SeasonNumber", new ValueInfo.Nullable(ValueInfo.Of<int>())),
            new NamedValue("EpisodeNumber", new ValueInfo.Nullable(ValueInfo.Of<int>())),
            new NamedValue("Year", new ValueInfo.Nullable(ValueInfo.Of<int>())),
            new NamedValue("RunTime", new ValueInfo.Nullable(ValueInfo.Of<TimeSpan>())),
        ]);

    public static ValueInfo PlayState { get; } = new ValueInfo.Enumeration("PlayState", ["Idle", "Playing", "Paused"]);

    /// <summary>A playback start or stop, as seen by the server.</summary>
    public static ValueInfo Playback { get; } = new ValueInfo.Record(
        "Playback",
        [
            new NamedValue("Player", Text),
            new NamedValue("UserName", OptionalText),
            new NamedValue("Item", MediaItem),
        ]);

    /// <summary>Sessions come and go, so they are a list on the server rather than Things.</summary>
    public static ValueInfo Sessions { get; } = new ValueInfo.List(new ValueInfo.Record(
        "Session",
        [
            new NamedValue("Id", Text),
            new NamedValue("Player", Text),
            new NamedValue("Client", OptionalText),
            new NamedValue("UserName", OptionalText),
            new NamedValue("State", PlayState),
            new NamedValue("NowPlaying", new ValueInfo.Nullable(MediaItem)),
        ]));
}
