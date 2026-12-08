namespace Metaspesa.Infrastructure.Scraping.Processing;

internal sealed class ProductProcessingOptions {
  public string[] KnownBrands { get; init; } = [];
  public Dictionary<string, string[]> BrandAliases { get; init; } = [];
}