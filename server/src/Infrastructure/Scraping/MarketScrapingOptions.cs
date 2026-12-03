namespace Metaspesa.Infrastructure.Scraping;

internal sealed class MarketScrapingOptions {
  public bool Enabled { get; init; }
  public string[] Markets { get; init; } = ["Alcampo", "Mercadona"];
  public string PostalCode { get; init; } = "38320";
  public TimeSpan Interval { get; init; } = TimeSpan.FromDays(7);
}