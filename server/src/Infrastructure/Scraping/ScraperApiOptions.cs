namespace Metaspesa.Infrastructure.Scraping;

internal sealed class ScraperApiOptions {
  public Uri BaseAddress { get; init; } = new("http://localhost:8000/");
  public string TokenSecretName { get; init; } = "scraper_api_token";
  public string? Token { get; init; }
  public int TimeoutSeconds { get; init; } = 300;
}