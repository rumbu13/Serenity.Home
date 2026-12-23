using Serenity.Description;
using Serenity.Discovery;

namespace Serenity.Providers.Unifi;

/// <summary>Turns UniFi's raw discovery into the public model.</summary>
internal static class UnifiDescriber
{
    public static ProviderModel Describe(string provider, IReadOnlyList<ThingInfo> things, DateTimeOffset discoveredAt)
    {
        TypeCollector types = new();
        List<ThingDescription> described = [];

        foreach (ThingInfo raw in things)
        {
            ThingBuilder thing = new(raw, types);
            foreach (RelationInfo relation in raw.Relations)
            {
                thing.Relate(relation.Name == "uplink" ? RelationType.ConnectedTo : RelationType.PartOf, relation.Target);
            }

            switch (raw.Kind)
            {
                case "device":
                    thing.Capability("Connectivity");
                    break;
                case "client":
                    thing.Capability("Connectivity");
                    thing.Writable("Blocked").Remove("Block", "Unblock");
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
