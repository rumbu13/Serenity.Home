using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace Serenity.Providers.Proxmox;

/// <summary>Minimal Proxmox VE API client for one server: GET requests returning <c>data</c>, authenticated with an API token.</summary>
internal sealed class ProxmoxApi
{
    private readonly HttpClient _http;

    public ProxmoxApi(IHttpClientFactory httpClientFactory, ProxmoxServerOptions server)
    {
        if (server.BaseUri is null)
        {
            throw new InvalidOperationException("A Proxmox server has no BaseUri.");
        }

        Server = server;
        _http = httpClientFactory.CreateClient(server.IgnoreCertificateErrors ? ProxmoxHttp.Insecure : ProxmoxHttp.Validating);
        _http.BaseAddress = new Uri(server.BaseUri, "/api2/json/");

        // Proxmox's token format is not a standard scheme parameter, so it is added without validation.
        _http.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", $"PVEAPIToken={server.TokenId}={server.TokenSecret}");
        _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    }

    public ProxmoxServerOptions Server { get; }

    /// <summary>POSTs form fields (Proxmox actions answer with a task id; the action runs in the background).</summary>
    public async Task PostAsync(string path, IReadOnlyDictionary<string, string>? form, CancellationToken cancellationToken)
    {
        using FormUrlEncodedContent content = new(form ?? new Dictionary<string, string>());
        using HttpResponseMessage response = await _http.PostAsync(path, content, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            string body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            throw new HttpRequestException($"Proxmox {Server.BaseUri} returned {(int)response.StatusCode} for {path}: {body}", null, response.StatusCode);
        }
    }

    /// <summary>GETs a path relative to <c>/api2/json/</c> and returns its <c>data</c>.</summary>
    public async Task<JsonElement> GetAsync(string path, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.GetAsync(path, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            string body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            throw new HttpRequestException($"Proxmox {Server.BaseUri} returned {(int)response.StatusCode} for {path}: {body}", null, response.StatusCode);
        }

        JsonElement root = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken).ConfigureAwait(false);
        return root.TryGetProperty("data", out JsonElement data) ? data.Clone() : default;
    }
}
