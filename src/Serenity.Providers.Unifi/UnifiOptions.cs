namespace Serenity.Providers.Unifi;

/// <summary>Options for the UniFi provider (<c>Serenity:Providers:Unifi</c>).</summary>
public sealed class UnifiOptions
{
    /// <summary>The console address, e.g. <c>https://192.168.1.1</c> for a UDM Pro.</summary>
    public Uri? BaseUri { get; set; }

    /// <summary>An API key (UniFi Network → Settings → Control Plane → Integrations). Keep it in user-secrets.</summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>Accept the console's certificate without validation (consoles ship a self-signed one).</summary>
    public bool IgnoreCertificateErrors { get; set; }

    /// <summary>How often the runtime reads the console.</summary>
    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(30);
}
