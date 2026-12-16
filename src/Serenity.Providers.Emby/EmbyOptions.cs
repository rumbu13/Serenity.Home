namespace Serenity.Providers.Emby;

/// <summary>Options for the Emby provider (<c>Serenity:Providers:Emby</c>).</summary>
public sealed class EmbyOptions
{
    /// <summary>The server address, e.g. <c>http://emby.lan:8096</c>.</summary>
    public Uri? BaseUri { get; set; }

    /// <summary>An API key (Emby dashboard → Advanced → API Keys). Keep it in user-secrets.</summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>Accept the server's certificate without validation (a self-signed certificate on HTTPS).</summary>
    public bool IgnoreCertificateErrors { get; set; }

    /// <summary>Players are devices used within this many days, so old browsers and phones drop out of the model.</summary>
    public int PlayerActiveDays { get; set; } = 30;

    /// <summary>How often the runtime reads sessions (playback events are seen within this delay).</summary>
    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(5);
}
