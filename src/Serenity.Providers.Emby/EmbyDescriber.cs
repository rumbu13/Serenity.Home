using Serenity.Description;
using Serenity.Discovery;

namespace Serenity.Providers.Emby;

/// <summary>Turns Emby's raw discovery into the public model.</summary>
internal static class EmbyDescriber
{
    public static ProviderModel Describe(string provider, IReadOnlyList<ThingInfo> things, DateTimeOffset discoveredAt)
    {
        // Players use the catalog's PlayState and MediaItem; Emby's richer item keeps its own name.
        TypeCollector types = new TypeCollector().Rename("PlayState", "PlayState").Rename("MediaItem", "EmbyItem");
        List<ThingDescription> described = [];

        foreach (ThingInfo raw in things)
        {
            ThingBuilder thing = new(raw, types);
            foreach (RelationInfo relation in raw.Relations)
            {
                thing.Relate(RelationType.PartOf, relation.Target);
            }

            switch (raw.Kind)
            {
                case "emby":
                    thing.Returns("RefreshLibraries", TypeRef.Of(Capabilities.Task));
                    break;
                case "library":
                    thing.Returns("Refresh", TypeRef.Of(Capabilities.Task));
                    break;
                case "player":
                    thing.Capability("MediaPlayer", replaces: ["State", "NowPlaying", "Position", "Pause", "Unpause", "Stop"]);
                    thing.Capability("Volume", replaces: ["SetVolume", "Mute", "Unmute"]);
                    break;
            }

            described.Add(thing.Build());
        }

        return new ProviderModel(provider, discoveredAt)
        {
            Things = [.. described.OrderBy(t => t.Id, StringComparer.Ordinal)],
            Types = types.UsedBy(described),
        };
    }
}
