using System.Xml.Linq;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Serenity.Discovery;
using Serenity.Runtime;

namespace Serenity.Providers.Bnr;

/// <summary>
/// Keeps the BNR rates current: reads the feed every <see cref="BnrOptions.PollInterval"/>. Rates are in lei for one
/// unit (100 HUF published as one number is divided by 100). A new day's rates show as a change of <c>Date</c>.
/// </summary>
/// <param name="provider">Discovery, run once at start.</param>
/// <param name="httpClientFactory">HTTP clients.</param>
/// <param name="options">The feed.</param>
/// <param name="logger">Logging.</param>
public sealed class BnrConnector(BnrProvider provider, IHttpClientFactory httpClientFactory, IOptions<BnrOptions> options, ILogger<BnrConnector> logger)
    : PollingConnector(provider, logger)
{
    private const string RatesId = "bnr:rates";

    /// <inheritdoc/>
    protected override string IdPrefix => "bnr:";

    /// <inheritdoc/>
    protected override TimeSpan Interval => options.Value.PollInterval;

    /// <inheritdoc/>
    protected override async Task PollAsync(IThingSink sink, CancellationToken cancellationToken)
    {
        XDocument feed = await BnrProvider.LoadAsync(httpClientFactory, options.Value, cancellationToken).ConfigureAwait(false);
        (DateOnly? date, List<BnrProvider.Rate> rates) = BnrProvider.Rates(feed);
        if (!Things.TryGetValue(RatesId, out ThingInfo? info))
        {
            return;
        }

        HashSet<string> properties = [.. info.Properties.Select(p => p.Name)];
        sink.Report(RatesId,
        [
            Values.OrUnknown("Date", date),
            .. rates.Where(r => properties.Contains(r.Currency)).Select(r => Values.Of(r.Currency, r.Value / r.Multiplier)),
        ]);
    }

    /// <inheritdoc/>
    public override Task ExecuteAsync(string thingId, string command, IReadOnlyList<object?> arguments, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("BNR rates have no commands.");
}
