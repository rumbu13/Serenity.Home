namespace Serenity.Providers.Emby;

/// <summary>Named HTTP clients for Emby.</summary>
internal static class EmbyHttp
{
    /// <summary>Validates server certificates.</summary>
    public const string Validating = "Serenity.Emby";

    /// <summary>Accepts any server certificate; only used with <see cref="EmbyOptions.IgnoreCertificateErrors"/>.</summary>
    public const string Insecure = "Serenity.Emby.Insecure";
}
