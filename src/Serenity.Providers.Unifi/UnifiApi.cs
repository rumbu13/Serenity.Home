using System.Net.Http.Json;
using System.Text.Json;

namespace Serenity.Providers.Unifi;

/// <summary>
/// Minimal client for the UniFi Network integration API (<c>/proxy/network/integration/v1</c>), authenticated with an API key.
/// </summary>
internal sealed class UnifiApi
{
    private const int PageSize = 200;
    private readonly HttpClient _http;

    public UnifiApi(IHttpClientFactory httpClientFactory, UnifiOptions options)
    {
        if (options.BaseUri is null)
        {
            throw new InvalidOperationException("UniFi has no BaseUri.");
        }

        _http = httpClientFactory.CreateClient(options.IgnoreCertificateErrors ? UnifiHttp.Insecure : UnifiHttp.Validating);
        _http.BaseAddress = new Uri(options.BaseUri, "/proxy/network/integration/v1/");
        _http.DefaultRequestHeaders.Add("X-API-KEY", options.ApiKey);
    }

    /// <summary>GETs one object.</summary>
    public async Task<JsonElement> GetAsync(string path, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.GetAsync(path, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            string body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            throw new HttpRequestException($"UniFi returned {(int)response.StatusCode} for {path}: {body}", null, response.StatusCode);
        }

        return await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>GETs every page of a list (<c>offset</c>/<c>limit</c>, items in <c>data</c>).</summary>
    public async Task<List<JsonElement>> GetAllAsync(string path, CancellationToken cancellationToken)
    {
        List<JsonElement> items = [];
        for (int offset = 0; ; offset += PageSize)
        {
            JsonElement page = await GetAsync($"{path}?offset={offset}&limit={PageSize}", cancellationToken).ConfigureAwait(false);
            if (!page.TryGetProperty("data", out JsonElement data) || data.ValueKind != JsonValueKind.Array)
            {
                return items;
            }

            items.AddRange(data.EnumerateArray().Select(i => i.Clone()));
            long total = page.TryGetProperty("totalCount", out JsonElement t) && t.TryGetInt64(out long n) ? n : items.Count;
            if (data.GetArrayLength() == 0 || items.Count >= total)
            {
                return items;
            }
        }
    }
}
