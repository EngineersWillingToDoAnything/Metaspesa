using Metaspesa.Domain.SharedKernel;

namespace Metaspesa.Domain.Markets;

public readonly record struct ProductFormatIdentity(Quantity Quantity) {
  public static ProductFormatIdentity Create(
    ProductFormatObservationParams observation
  ) {
    ArgumentNullException.ThrowIfNull(observation);

    return new ProductFormatIdentity(
      Quantity.Create(observation.Quantity, observation.UnitOfMeasure));
  }
}