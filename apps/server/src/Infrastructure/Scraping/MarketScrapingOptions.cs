namespace Metaspesa.Infrastructure.Scraping;

internal sealed class MarketScrapingOptions {
  public bool Enabled { get; init; }
  public string[] Markets { get; set; } = [];
  public required string PostalCode { get; init; }
  public required TimeSpan Interval { get; init; }
}