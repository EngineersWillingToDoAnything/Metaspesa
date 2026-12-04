namespace Metaspesa.Application.Abstractions.Markets;

public interface IObservationQuarantineRepository {
  Task SaveBatchAsync(
    IReadOnlyCollection<ProductObservationFailure> failures,
    CancellationToken cancellationToken);
}