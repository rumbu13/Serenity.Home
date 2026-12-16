namespace Serenity.Providers.Proxmox;

/// <summary>Named HTTP clients for Proxmox.</summary>
internal static class ProxmoxHttp
{
    /// <summary>Validates server certificates.</summary>
    public const string Validating = "Serenity.Proxmox";

    /// <summary>Accepts any server certificate; only used when a server sets <see cref="ProxmoxServerOptions.IgnoreCertificateErrors"/>.</summary>
    public const string Insecure = "Serenity.Proxmox.Insecure";
}
