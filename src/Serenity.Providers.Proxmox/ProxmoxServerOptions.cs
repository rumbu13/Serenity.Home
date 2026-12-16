namespace Serenity.Providers.Proxmox;

/// <summary>One Proxmox VE server.</summary>
public sealed class ProxmoxServerOptions
{
    /// <summary>The API address, e.g. <c>https://pve1.lan:8006</c>.</summary>
    public Uri? BaseUri { get; set; }

    /// <summary>The API token id, e.g. <c>root@pam!serenity</c> (Datacenter → Permissions → API Tokens).</summary>
    public string TokenId { get; set; } = string.Empty;

    /// <summary>The API token secret. Keep it in user-secrets.</summary>
    public string TokenSecret { get; set; } = string.Empty;

    /// <summary>Accept the server's certificate without validation (Proxmox ships a self-signed one).</summary>
    public bool IgnoreCertificateErrors { get; set; }
}
