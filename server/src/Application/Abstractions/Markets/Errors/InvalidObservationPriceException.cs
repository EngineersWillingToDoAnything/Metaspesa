using Metaspesa.Domain.Markets.Errors;

namespace Metaspesa.Application.Abstractions.Markets.Errors;

public sealed class InvalidObservationPriceException : MarketDomainException {
  public InvalidObservationPriceException() : this(null) { }

  public InvalidObservationPriceException(string? priceText)
    : base("Market.Observation.InvalidPrice", MessageFor(priceText)) { }

  public InvalidObservationPriceException(string? priceText, Exception innerException)
    : base("Market.Observation.InvalidPrice", MessageFor(priceText), innerException) { }

  private static string MessageFor(string? priceText) => priceText is null
    ? "The observation price cannot be parsed."
    : $"The observation price '{priceText}' cannot be parsed.";
}