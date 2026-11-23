namespace Metaspesa.Application.Abstractions.Markets;

#pragma warning disable CA1054, CA1056 // Preserve the retailer's unprocessed image URL text.
public sealed record RawProductObservation(
  string Name,
  string PriceText,
  string Category,
  string Subcategory,
  string ImageUrl,
  string? QuantityText);
#pragma warning restore CA1054, CA1056