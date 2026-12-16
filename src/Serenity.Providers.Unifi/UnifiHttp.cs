namespace Serenity.Providers.Unifi;

/// <summary>Named HTTP clients for UniFi.</summary>
internal static class UnifiHttp
{
    /// <summary>Validates server certificates.</summary>
    public const string Validating = "Serenity.Unifi";

    /// <summary>Accepts any server certificate; only used with <see cref="UnifiOptions.IgnoreCertificateErrors"/>.</summary>
    public const string Insecure = "Serenity.Unifi.Insecure";
}
