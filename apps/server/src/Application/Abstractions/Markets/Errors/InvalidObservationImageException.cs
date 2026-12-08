using Metaspesa.Domain.Markets.Errors;

namespace Metaspesa.Application.Abstractions.Markets.Errors;

public sealed class InvalidObservationImageException : MarketDomainException {
  public InvalidObservationImageException() : this(null) { }

  public InvalidObservationImageException(string? imageText)
    : base("Market.Observation.InvalidImage", MessageFor(imageText)) { }

  public InvalidObservationImageException(string? imageText, Exception innerException)
    : base("Market.Observation.InvalidImage", MessageFor(imageText), innerException) { }

  private static string MessageFor(string? imageText) => imageText is null
    ? "The observation image URL is invalid."
    : $"The observation image URL '{imageText}' is invalid.";
}