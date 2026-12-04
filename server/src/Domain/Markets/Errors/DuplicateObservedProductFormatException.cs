namespace Metaspesa.Domain.Markets.Errors;

public class DuplicateObservedProductFormatException : MarketDomainException {
  public DuplicateObservedProductFormatException() { }

  public DuplicateObservedProductFormatException(ProductFormatIdentity identity)
    : base("Market.ProductObservation.DuplicateFormat",
      $"Format '{identity.Quantity.Amount} {identity.Quantity.UnitOfMeasure}' occurs more than once in the observation.") { }

  public DuplicateObservedProductFormatException(string message) : base(message) { }

  public DuplicateObservedProductFormatException(string message, Exception innerException)
    : base(message, innerException) { }
}