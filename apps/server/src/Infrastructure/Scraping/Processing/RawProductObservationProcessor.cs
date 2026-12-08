using System.Globalization;
using Metaspesa.Application.Abstractions.Markets;
using Metaspesa.Application.Abstractions.Markets.Errors;

namespace Metaspesa.Infrastructure.Scraping.Processing;

internal sealed class RawProductObservationProcessor(
  QuantityTextParser quantityParser,
  ProductNameCleaner nameCleaner,
  BrandExtractor brandExtractor,
  UnitOfMeasureNormalizer unitNormalizer
) : IRawProductObservationProcessor {
  public ProcessedProductObservation Process(
    RawProductObservation observation
  ) {
    ArgumentNullException.ThrowIfNull(observation);
    ExtractedQuantity quantity =
      quantityParser.Parse(observation.QuantityText);
    string unit = unitNormalizer.Normalize(quantity.UnitOfMeasure);

    ExtractedBrand brand = brandExtractor.Extract(
      nameCleaner.Clean(observation.Name));

    decimal price = ParsePrice(observation);
    Uri image = ParseImage(observation);

    return new ProcessedProductObservation(
      brand.ProductName,
      brand.BrandName,
      price,
      quantity.Quantity,
      unit,
      image);
  }

  private static Uri ParseImage(RawProductObservation observation) {
    string sanitizedUrl = TextSanitizer.Sanitize(observation.ImageUrl);
    if (
      Uri.TryCreate(sanitizedUrl, UriKind.Absolute, out Uri? image) &&
      image.IsWellFormedOriginalString()
    ) {
      return image;
    }

    throw new InvalidObservationImageException(observation.ImageUrl);
  }

  private static decimal ParsePrice(RawProductObservation observation) {
    string priceText = observation.PriceText.Trim()
      .TrimEnd('€')
      .Trim()
      .Replace(',', '.');

    const NumberStyles Style = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;
    if (decimal.TryParse(priceText, Style, CultureInfo.InvariantCulture, out decimal price)) {
      return price;
    }
    throw new InvalidObservationPriceException(observation.PriceText);
  }
}