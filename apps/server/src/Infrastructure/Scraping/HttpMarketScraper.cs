using System.Text.Json;
using Metaspesa.Application.Abstractions.Markets;
using Metaspesa.Infrastructure.Scraping.Generated;
using ProductResponse = Metaspesa.Infrastructure.Scraping.Generated.Models.RawProductObservation;

namespace Metaspesa.Infrastructure.Scraping;

internal sealed class HttpMarketScraper(
  ScraperApiClient client
) : IMarketScraper {
  public async Task<IReadOnlyCollection<string>> GetCategoriesAsync(
    string marketName,
    string postalCode,
    CancellationToken cancellationToken = default
  ) {
    List<string> categories = await client.Api.V1.Markets[marketName].Categories.GetAsync(
      request => request.QueryParameters.PostalCode = postalCode,
      cancellationToken)
      ?? throw new JsonException("Scraper API returned no categories array.");

    if (categories.Any(category => category is null)) {
      throw new JsonException("Scraper API returned a null category name.");
    }
    return categories;
  }

  public async Task<IReadOnlyCollection<RawProductObservation>> GetCategoryProductsAsync(
    string marketName,
    string categoryName,
    string postalCode,
    CancellationToken cancellationToken = default
  ) {
    List<ProductResponse> products =
      await client.Api.V1.Markets[marketName].Categories[categoryName].Products.GetAsync(
        request => request.QueryParameters.PostalCode = postalCode,
        cancellationToken)
      ?? throw new JsonException("Scraper API returned no products array.");

    return [.. products.Select(MapProduct)];
  }

  private static RawProductObservation MapProduct(ProductResponse? product) {
    if (product is null) {
      throw new JsonException("Scraper API returned a null product.");
    }
    return new RawProductObservation(
      Required(product.Name, "name"),
      Required(product.PriceText, "price_text"),
      Required(product.Category, "category"),
      Required(product.Subcategory, "subcategory"),
      Required(product.ImageUrl, "image_url"),
      product.QuantityText?.String);
  }

  private static string Required(string? value, string fieldName) {
    return value ?? throw new JsonException($"Scraper product is missing '{fieldName}'.");
  }
}