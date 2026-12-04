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
    if (!Uri.TryCreate(TextSanitizer.Sanitize(observation.ImageUrl),
      UriKind.Absolute, out Uri? image)) {
      throw new InvalidObservationImageException(observation.ImageUrl);
    }

    return new ProcessedProductObservation(
      brand.ProductName,
      brand.BrandName,
      price,
      quantity.Quantity,
      unit,
      image);
  }

  private static decimal ParsePrice(RawProductObservation observation) {
    string priceText = observation.PriceText.Trim().TrimEnd('€').Trim();
    if (!decimal.TryParse(
      priceText.Replace(',', '.'),
      NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
      CultureInfo.InvariantCulture, out decimal price)) {
      throw new InvalidObservationPriceException(observation.PriceText);
    }
    return price;
  }
}