using System.Net.Http.Json;
using System.Text.Json;

namespace Serenity.Providers.Emby;

/// <summary>Minimal client for the Emby REST API, authenticated with an API key.</summary>
internal sealed class EmbyApi
{
    private readonly HttpClient _http;

    public EmbyApi(IHttpClientFactory httpClientFactory, EmbyOptions options)
    {
        if (options.BaseUri is null)
        {
            throw new InvalidOperationException("Emby has no BaseUri.");
        }

        _http = httpClientFactory.CreateClient(options.IgnoreCertificateErrors ? EmbyHttp.Insecure : EmbyHttp.Validating);
        _http.BaseAddress = new Uri(options.BaseUri, "/emby/");
        _http.DefaultRequestHeaders.Add("X-Emby-Token", options.ApiKey);
    }

    /// <summary>POSTs to the API; <paramref name="body"/> as JSON when given.</summary>
    public async Task PostAsync(string path, object? body, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = body is null
            ? await _http.PostAsync(path, null, cancellationToken).ConfigureAwait(false)
            : await _http.PostAsJsonAsync(path, body, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            string text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            throw new HttpRequestException($"Emby returned {(int)response.StatusCode} for {path}: {text}", null, response.StatusCode);
        }
    }

    /// <summary>GETs a JSON value.</summary>
    public async Task<JsonElement> GetAsync(string path, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.GetAsync(path, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            string body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            throw new HttpRequestException($"Emby returned {(int)response.StatusCode} for {path}: {body}", null, response.StatusCode);
        }

        return await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken).ConfigureAwait(false);
    }
}
