using System.Net.Http.Json;
using HomeAssistant.Client.Models;
using HomeAssistant.Client.Serialization;

namespace HomeAssistant.Client.Transport;

/// <summary><see cref="IHARestClient"/> over <see cref="IHttpClientFactory"/>.</summary>
/// <remarks>
/// A new <see cref="HttpClient"/> is created per request from the named client registered by
/// <c>AddHomeAssistantClient</c>, so this class can be a singleton without pinning one connection forever.
/// </remarks>
/// <param name="httpClientFactory">Creates the named REST client (base address and token configured at registration).</param>
public sealed class HARestClient(IHttpClientFactory httpClientFactory) : IHARestClient
{
    /// <inheritdoc/>
    public Task<HAConfig> GetConfigAsync(CancellationToken cancellationToken = default) =>
        GetAsync<HAConfig>("/api/config", cancellationToken);

    /// <inheritdoc/>
    public Task<IReadOnlyList<HAEntityState>> GetStatesAsync(CancellationToken cancellationToken = default) =>
        GetAsync<IReadOnlyList<HAEntityState>>("/api/states", cancellationToken);

    /// <inheritdoc/>
    public Task<HAEntityState> GetStateAsync(string entityId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(entityId);
        return GetAsync<HAEntityState>($"/api/states/{Uri.EscapeDataString(entityId)}", cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<HAEntityState>> CallServiceAsync(
        string domain,
        string service,
        object? serviceData = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(domain);
        ArgumentException.ThrowIfNullOrWhiteSpace(service);

        string path = $"/api/services/{Uri.EscapeDataString(domain)}/{Uri.EscapeDataString(service)}";
        HttpClient http = httpClientFactory.CreateClient(HAHttp.RestClientName);

        using HttpResponseMessage response = await http
            .PostAsJsonAsync(path, serviceData ?? new { }, HAJson.SerializerOptions, cancellationToken)
            .ConfigureAwait(false);

        await HAHttp.EnsureSuccessAsync(response, cancellationToken).ConfigureAwait(false);
        return await response.Content.ReadFromJsonAsync<IReadOnlyList<HAEntityState>>(HAJson.SerializerOptions, cancellationToken).ConfigureAwait(false) ?? [];
    }

    private async Task<T> GetAsync<T>(string path, CancellationToken cancellationToken)
    {
        HttpClient http = httpClientFactory.CreateClient(HAHttp.RestClientName);

        using HttpResponseMessage response = await http.GetAsync(path, cancellationToken).ConfigureAwait(false);
        await HAHttp.EnsureSuccessAsync(response, cancellationToken).ConfigureAwait(false);
        return await HAHttp.ReadAsync<T>(response, path, cancellationToken).ConfigureAwait(false);
    }
}
