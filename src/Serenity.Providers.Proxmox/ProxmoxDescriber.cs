using Serenity.Description;
using Serenity.Discovery;

namespace Serenity.Providers.Proxmox;

/// <summary>Turns Proxmox's raw discovery into the public model.</summary>
internal static class ProxmoxDescriber
{
    public static ProviderModel Describe(string provider, IReadOnlyList<ThingInfo> things, DateTimeOffset discoveredAt)
    {
        TypeCollector types = new();
        List<ThingDescription> described = [];

        // Pools are not in the fixed relation set; a guest's pool is a property instead.
        foreach (ThingInfo raw in things.Where(t => t.Kind != "pool"))
        {
            ThingBuilder thing = new(raw, types);
            foreach (RelationInfo relation in raw.Relations)
            {
                switch (relation.Name)
                {
                    case "cluster":
                        thing.Relate(RelationType.PartOf, relation.Target);
                        break;
                    case "node":
                        thing.Relate(raw.Kind is "lxc" or "qemu" ? RelationType.HostedBy : RelationType.PartOf, relation.Target);
                        break;
                    case "tag":
                        thing.Relate(RelationType.Label, relation.Target);
                        break;
                }
            }

            switch (raw.Kind)
            {
                case "tag":
                    thing.Kind = "label";
                    break;
                case "node":
                    thing.Capability("Connectivity", replaces: ["Status"]);
                    thing.Capability("Resources");
                    break;
                case "lxc" or "qemu":
                    thing.Capability("Lifecycle", replaces: ["Start", "Stop", "Reboot"]);
                    thing.Capability("Resources");
                    thing.Returns("Snapshot", TypeRef.Of(Capabilities.Task)).Returns("Rollback", TypeRef.Of(Capabilities.Task));
                    if (raw.Relations.Any(r => r.Name == "pool"))
                    {
                        thing.Add(new PropertyDescription("Pool", new TypeRef.NullableOf(TypeRef.String)));
                    }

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
