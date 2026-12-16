using HomeAssistant.Client.Models;

namespace HomeAssistant.Client;

/// <summary>Client for the Home Assistant REST API (<c>/api/...</c>).</summary>
/// <remarks>Failed requests throw <see cref="HttpRequestException"/> with the status code and Home Assistant's error message.</remarks>
public interface IHARestClient
{
    /// <summary>Gets the configuration (<c>GET /api/config</c>).</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    Task<HAConfig> GetConfigAsync(CancellationToken cancellationToken = default);

    /// <summary>Gets the states of all entities (<c>GET /api/states</c>).</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    Task<IReadOnlyList<HAEntityState>> GetStatesAsync(CancellationToken cancellationToken = default);

    /// <summary>Gets the state of one entity (<c>GET /api/states/&lt;entity_id&gt;</c>).</summary>
    /// <param name="entityId">The entity id, e.g. <c>light.kitchen</c>.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    Task<HAEntityState> GetStateAsync(
        string entityId,
        CancellationToken cancellationToken = default);

    /// <summary>Calls a service (<c>POST /api/services/&lt;domain&gt;/&lt;service&gt;</c>).</summary>
    /// <param name="domain">The service domain, e.g. <c>light</c>.</param>
    /// <param name="service">The service name, e.g. <c>turn_on</c>.</param>
    /// <param name="serviceData">The service data, including <c>entity_id</c> for targeted services; serialized with snake_case names.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The states that changed while the service ran.</returns>
    Task<IReadOnlyList<HAEntityState>> CallServiceAsync(
        string domain,
        string service,
        object? serviceData = null,
        CancellationToken cancellationToken = default);
}
