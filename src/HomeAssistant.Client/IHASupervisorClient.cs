using HomeAssistant.Client.Models.Supervisor;

namespace HomeAssistant.Client;

/// <summary>
/// Client for the Supervisor API, available to Home Assistant add-ons (<c>http://supervisor/</c>).
/// </summary>
/// <remarks>
/// Responses are unwrapped from the Supervisor envelope (<c>{"result": "ok", "data": ...}</c>). A <c>result</c> other than
/// <c>ok</c> throws <see cref="InvalidOperationException"/>; HTTP errors throw <see cref="HttpRequestException"/>.
/// </remarks>
public interface IHASupervisorClient
{
    /// <summary>Gets Supervisor information (<c>GET /info</c>).</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    Task<HASupervisorInfo> GetInfoAsync(CancellationToken cancellationToken = default);

    /// <summary>Gets Home Assistant Core information (<c>GET /core/info</c>).</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    Task<HASupervisorCoreInfo> GetCoreInfoAsync(CancellationToken cancellationToken = default);

    /// <summary>Gets information about the calling add-on (<c>GET /addons/self/info</c>).</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    Task<HASupervisorAddonInfo> GetSelfAddonInfoAsync(CancellationToken cancellationToken = default);

    /// <summary>Sends any Supervisor request and returns its unwrapped <c>data</c>.</summary>
    /// <typeparam name="TResponse">The type of <c>data</c>.</typeparam>
    /// <param name="method">The HTTP method.</param>
    /// <param name="relativePath">The path relative to the Supervisor base address, e.g. <c>/addons</c>.</param>
    /// <param name="body">The request body, serialized as JSON with snake_case names; <see langword="null"/> for none.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    Task<TResponse> SendRawAsync<TResponse>(
        HttpMethod method,
        string relativePath,
        object? body = null,
        CancellationToken cancellationToken = default);
}
