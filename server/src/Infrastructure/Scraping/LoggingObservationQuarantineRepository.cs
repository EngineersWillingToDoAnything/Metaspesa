using Metaspesa.Application.Abstractions.Markets;
using Microsoft.Extensions.Logging;

namespace Metaspesa.Infrastructure.Scraping;

internal sealed partial class LoggingObservationQuarantineRepository(
  ILogger<LoggingObservationQuarantineRepository> logger
) : IObservationQuarantineRepository {
  public Task SaveBatchAsync(
    IReadOnlyCollection<ProductObservationFailure> failures,
    CancellationToken cancellationToken
  ) {
    foreach (ProductObservationFailure failure in failures) {
      LogQuarantined(failure.Error,
        failure.MarketId,
        failure.Category,
        failure.ObservedOn,
        failure.Sources.Length,
        failure.Error.GetType().Name);
    }
    return Task.CompletedTask;
  }

  [LoggerMessage(
    LogLevel.Warning,
    "Quarantine candidate in market '{MarketId}', category '{Category}', date {ObservedOn}: {ObservationCount} observations, {FailureType}.")]
  private partial void LogQuarantined(
    Exception error,
    Guid marketId,
    string category,
    DateOnly observedOn,
    int observationCount,
    string failureType);
}