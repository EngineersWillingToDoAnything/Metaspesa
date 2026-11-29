using System.Globalization;
using Metaspesa.Application.Abstractions.Markets;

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
    var image = new Uri(TextSanitizer.Sanitize(observation.ImageUrl),
      UriKind.Absolute);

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
    decimal price = decimal.Parse(
      priceText.Replace(',', '.'),
      NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
      CultureInfo.InvariantCulture);
    return price;
  }
}