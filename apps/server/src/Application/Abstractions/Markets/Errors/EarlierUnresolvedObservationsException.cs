using Metaspesa.Domain.Markets.Errors;

namespace Metaspesa.Application.Abstractions.Markets.Errors;

public sealed class EarlierUnresolvedObservationsException : MarketDomainException {
  public EarlierUnresolvedObservationsException() : this("An earlier observation date remains unresolved.") { }

  public EarlierUnresolvedObservationsException(string message)
    : base("Market.Observation.EarlierUnresolvedDate", message) { }

  public EarlierUnresolvedObservationsException(string message, Exception innerException)
    : base("Market.Observation.EarlierUnresolvedDate", message, innerException) { }

  public EarlierUnresolvedObservationsException(
    DateOnly requestedDate, DateOnly earliestUnresolvedDate
  ) : this($"Cannot replay {requestedDate:yyyy-MM-dd}. Replay unresolved observations from {earliestUnresolvedDate:yyyy-MM-dd} first.") {
    RequestedDate = requestedDate;
    EarliestUnresolvedDate = earliestUnresolvedDate;
  }

  public DateOnly RequestedDate { get; }
  public DateOnly EarliestUnresolvedDate { get; }
}