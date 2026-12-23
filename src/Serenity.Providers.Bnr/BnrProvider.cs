using System.Globalization;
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
    public Serenity.Description.ProviderModel Describe(IReadOnlyList<ThingInfo> things, DateTimeOffset discoveredAt)
    {
        Serenity.Description.TypeCollector types = new();
        List<Serenity.Description.ThingDescription> described = [.. things.Select(t => new Serenity.Description.ThingBuilder(t, types).Build())];
        return new(Name, discoveredAt) { Things = described, Types = types.UsedBy(described) };
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<ThingInfo>> DiscoverAsync(CancellationToken cancellationToken)
    {
        BnrOptions settings = options.Value;
        XDocument feed = await LoadAsync(httpClientFactory, settings, cancellationToken).ConfigureAwait(false);

        HashSet<string> wanted = new(settings.Currencies, StringComparer.OrdinalIgnoreCase);
        List<PropertyInfo> properties = [new("Date", ValueInfo.Of<DateOnly>())];

        foreach (Rate rate in Rates(feed).Rates.Where(r => wanted.Count == 0 || wanted.Contains(r.Currency)))
        {
            properties.Add(new PropertyInfo(rate.Currency, ValueInfo.Of<decimal>() with { Unit = "RON" })
            {
                Hints = rate.Multiplier != 1
                    ? new Dictionary<string, string> { ["multiplier"] = rate.Multiplier.ToString(CultureInfo.InvariantCulture) }
                    : new(),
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

    /// <summary>Downloads the feed; fails clearly when BNR answers with something else than XML (the feed moved).</summary>
    internal static async Task<XDocument> LoadAsync(IHttpClientFactory httpClientFactory, BnrOptions settings, CancellationToken cancellationToken)
    {
        HttpClient http = httpClientFactory.CreateClient(HttpClientName);
        using HttpResponseMessage response = await http.GetAsync(settings.FeedUri, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentType?.MediaType is { } mediaType && !mediaType.Contains("xml", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"BNR returned {mediaType} instead of XML from {settings.FeedUri}; the feed may have moved (set Serenity:Providers:Bnr:FeedUri).");
        }

        await using Stream stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        return await XDocument.LoadAsync(stream, LoadOptions.None, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// The latest day's rates. Elements are matched by local name, since the namespace changed from http:// to
    /// https://www.bnr.ro/xsd with the move to curs.bnr.ro.
    /// </summary>
    internal static (DateOnly? Date, List<Rate> Rates) Rates(XDocument feed)
    {
        XElement? cube = feed.Descendants().LastOrDefault(e => e.Name.LocalName == "Cube");
        DateOnly? date = DateOnly.TryParse((string?)cube?.Attribute("date"), CultureInfo.InvariantCulture, out DateOnly d) ? d : null;
        List<Rate> rates = [];
        foreach (XElement rate in cube?.Elements().Where(e => e.Name.LocalName == "Rate") ?? [])
        {
            if ((string?)rate.Attribute("currency") is { } currency
                && decimal.TryParse(rate.Value, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal value))
            {
                int multiplier = int.TryParse((string?)rate.Attribute("multiplier"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int m) && m > 0 ? m : 1;
                rates.Add(new Rate(currency.ToUpperInvariant(), value, multiplier));
            }
        }

        return (date, rates);
    }

    /// <summary>One currency's rate as published: <paramref name="Value"/> lei for <paramref name="Multiplier"/> units.</summary>
    internal readonly record struct Rate(string Currency, decimal Value, int Multiplier);
}
