namespace Metaspesa.Application.Abstractions.Markets;

public interface IObservationQuarantineRepository {
  Task SaveBatchAsync(
    IReadOnlyCollection<QuarantinedProductObservation> incidents,
    CancellationToken cancellationToken);

  Task<IReadOnlyCollection<QuarantinedProductObservation>> GetUnresolvedAsync(
    DateOnly observedOn, CancellationToken cancellationToken);

  Task<DateOnly?> GetEarliestUnresolvedDateAsync(
    CancellationToken cancellationToken);
}