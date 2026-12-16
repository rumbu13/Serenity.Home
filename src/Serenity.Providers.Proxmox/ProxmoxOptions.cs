namespace Serenity.Providers.Proxmox;

/// <summary>Options for the Proxmox provider (<c>Serenity:Providers:Proxmox</c>).</summary>
public sealed class ProxmoxOptions
{
    /// <summary>The Proxmox servers. Several servers of one cluster are fine: the cluster is reported once.</summary>
    public IList<ProxmoxServerOptions> Servers { get; } = [];

    /// <summary>How often the runtime reads the servers.</summary>
    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(30);
}
