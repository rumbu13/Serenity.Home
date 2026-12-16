using System.Net.Http.Json;
using HomeAssistant.Client.Serialization;

namespace HomeAssistant.Client.Transport;

/// <summary>HTTP helpers shared by the REST and Supervisor clients.</summary>
internal static class HAHttp
{
    /// <summary>The named <see cref="HttpClient"/> for the REST API.</summary>
    public const string RestClientName = "HomeAssistant.Rest";

    /// <summary>The named <see cref="HttpClient"/> for the Supervisor API.</summary>
    public const string SupervisorClientName = "HomeAssistant.Supervisor";

    /// <summary>
    /// Like <see cref="HttpResponseMessage.EnsureSuccessStatusCode"/>, but the exception message includes the start of the
    /// response body, where Home Assistant explains what was wrong.
    /// </summary>
    public static async Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        string body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (body.Length > 500)
        {
            body = string.Concat(body.AsSpan(0, 500), "…");
        }

        throw new HttpRequestException(
            $"Home Assistant returned {(int)response.StatusCode} {response.ReasonPhrase} for {response.RequestMessage?.Method} {response.RequestMessage?.RequestUri?.AbsolutePath}: {body}",
            inner: null,
            response.StatusCode);
    }

    /// <summary>Reads a JSON body, failing clearly when it is empty.</summary>
    public static async Task<T> ReadAsync<T>(HttpResponseMessage response, string path, CancellationToken cancellationToken) =>
        await response.Content.ReadFromJsonAsync<T>(HAJson.SerializerOptions, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Empty response from Home Assistant endpoint '{path}'.");
}
