namespace Metaspesa.Application.Abstractions.Markets;

public sealed record ProcessedProductObservation(
  string Name,
  string? BrandName,
  decimal Price,
  decimal Quantity,
  string UnitOfMeasure,
  Uri ImageUrl);