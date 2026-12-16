namespace Serenity.Providers.Bnr;

/// <summary>Options for the BNR exchange rate provider (<c>Serenity:Providers:Bnr</c>).</summary>
public sealed class BnrOptions
{
    /// <summary>Turns the provider on. The feed is public, so there is no secret to switch on.</summary>
    public bool Enabled { get; set; }

    /// <summary>The daily reference rates feed (moved from www.bnr.ro to curs.bnr.ro in August 2026).</summary>
    public Uri FeedUri { get; set; } = new("https://curs.bnr.ro/nbrfxrates.xml");

    /// <summary>The currencies to expose (<c>EUR</c>, <c>USD</c>...). Empty means every currency in the feed.</summary>
    public IList<string> Currencies { get; } = [];

    /// <summary>How often the runtime reads the feed (BNR publishes once per banking day, shortly after 13:00).</summary>
    public TimeSpan PollInterval { get; set; } = TimeSpan.FromHours(1);
}
