namespace Metaspesa.Domain.Markets.Errors;

public class InsufficientPriceHistoryException : MarketDomainException {
  public InsufficientPriceHistoryException() { }

  public InsufficientPriceHistoryException(
    ProductFormatId formatId, ObservationDate observedOn
  ) : base("Market.ProductObservation.InsufficientPriceHistory",
    $"Price history covering observation '{observedOn.Value:O}' for format '{formatId}' has not been loaded.") { }

  public InsufficientPriceHistoryException(
    ProductFormatId formatId, ObservationDate observedOn, DateOnly historyFrom
  ) : base("Market.ProductObservation.InsufficientPriceHistory",
    $"Price history for format '{formatId}' starts at '{historyFrom:O}' and does not cover observation '{observedOn.Value:O}'.") {
  }

  public InsufficientPriceHistoryException(string message) : base(message) { }

  public InsufficientPriceHistoryException(string message, Exception innerException)
    : base(message, innerException) { }
}