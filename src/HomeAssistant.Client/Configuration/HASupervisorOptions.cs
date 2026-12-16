namespace HomeAssistant.Client.Configuration;

/// <summary>Options for the Supervisor API client.</summary>
public sealed class HASupervisorOptions
{
    /// <summary>The usual configuration section: <c>HomeAssistant:Supervisor</c>.</summary>
    public const string SectionName = "HomeAssistant:Supervisor";

    /// <summary>The Supervisor base URL; <c>http://supervisor/</c> inside an add-on.</summary>
    public Uri BaseUri { get; set; } = new("http://supervisor/");

    /// <summary>The Supervisor token. When empty, the <c>SUPERVISOR_TOKEN</c> environment variable (set for add-ons) is used.</summary>
    public string? SupervisorToken { get; set; }
}
