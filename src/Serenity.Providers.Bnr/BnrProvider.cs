using System.Xml.Linq;
using Microsoft.Extensions.Options;
using Serenity.Discovery;

namespace Serenity.Providers.Bnr;

/// <summary>
/// Discovers the National Bank of Romania reference rates: one Thing with a property per currency, in lei for one
/// unit of the currency (the feed's multipliers, e.g. 100 HUF, are already divided out).
/// </summary>
public sealed class BnrProvider(IHttpClientFactory httpClientFactory, IOptions<BnrOptions> options) : IProvider
{
    /// <summary>The name of the HTTP client used for the feed.</summary>
    public const string HttpClientName = "Serenity.Bnr";

    /// <inheritdoc/>
    public string Name => "Bnr";

    /// <inheritdoc/>
    public async Task<IReadOnlyList<ThingInfo>> DiscoverAsync(CancellationToken cancellationToken)
    {
        BnrOptions settings = options.Value;
        HttpClient http = httpClientFactory.CreateClient(HttpClientName);
        using HttpResponseMessage response = await http.GetAsync(settings.FeedUri, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentType?.MediaType is { } mediaType && !mediaType.Contains("xml", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"BNR returned {mediaType} instead of XML from {settings.FeedUri}; the feed may have moved (set Serenity:Providers:Bnr:FeedUri).");
        }

        await using Stream stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        XDocument feed = await XDocument.LoadAsync(stream, LoadOptions.None, cancellationToken).ConfigureAwait(false);

        HashSet<string> wanted = new(settings.Currencies, StringComparer.OrdinalIgnoreCase);
        List<PropertyInfo> properties = [new("Date", ValueInfo.Of<DateOnly>())];

        // The latest Cube holds today's rates; the currency set is the same every day. Elements are matched by local
        // name, since the namespace changed from http:// to https://www.bnr.ro/xsd with the move.
        XElement? cube = feed.Descendants().LastOrDefault(e => e.Name.LocalName == "Cube");
        foreach (XElement rate in cube?.Elements().Where(e => e.Name.LocalName == "Rate") ?? [])
        {
            string? currency = (string?)rate.Attribute("currency");
            if (currency is null || (wanted.Count > 0 && !wanted.Contains(currency)))
            {
                continue;
            }

            properties.Add(new PropertyInfo(currency.ToUpperInvariant(), ValueInfo.Of<decimal>() with { Unit = "RON" })
            {
                Hints = (string?)rate.Attribute("multiplier") is { } multiplier ? new Dictionary<string, string> { ["multiplier"] = multiplier } : new(),
            });
        }

        return
        [
            new ThingInfo("bnr:rates", "BNR", "rates")
            {
                Properties = properties,
                Hints = new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["source"] = settings.FeedUri.AbsoluteUri,
                    ["published"] = "banking days, shortly after 13:00 Romania time",
                },
            },
        ];
    }
}
