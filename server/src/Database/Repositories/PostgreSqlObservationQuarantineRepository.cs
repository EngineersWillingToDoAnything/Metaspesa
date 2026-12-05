using System.Text.Json;
using Metaspesa.Application.Abstractions.Markets;
using Metaspesa.Database.Entities;
using Metaspesa.Domain.Markets.Errors;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Metaspesa.Database.Repositories;

internal sealed class PostgreSqlObservationQuarantineRepository(
  MainContext context,
  TimeProvider timeProvider
) : IObservationQuarantineRepository {
  public async Task SaveBatchAsync(
    IReadOnlyCollection<ProductObservationFailure> failures,
    CancellationToken cancellationToken
  ) {
    ArgumentNullException.ThrowIfNull(failures);
    if (failures.Count == 0) {
      return;
    }

    var attemptId = Guid.CreateVersion7();
    DateTimeOffset createdAt = timeProvider.GetUtcNow();
    ObservationQuarantineIncidentDbEntity[] incidents = [.. failures
      .Select(failure => CreateDbEntity(failure, attemptId, createdAt))
    ];

    await using IDbContextTransaction transaction = await context.Database
      .BeginTransactionAsync(cancellationToken);

    Guid[] ids = [.. incidents.Select(incident => incident.Id)];
    Guid[] attemptIds = [.. incidents.Select(incident => incident.AttemptId)];
    Guid[] marketIds = [.. incidents.Select(incident => incident.MarketId)];
    string[] categories = [.. incidents.Select(incident => incident.Category)];
    DateOnly[] dates = [.. incidents.Select(incident => incident.ObservedOn)];
    DateTimeOffset[] createdTimes = [.. incidents.Select(incident => incident.CreatedAt)];
    string[] codes = [.. incidents.Select(incident => incident.ErrorCode)];
    string[] messages = [.. incidents.Select(incident => incident.ErrorMessage)];
    string[] diagnostics = [.. incidents.Select(incident => incident.Diagnostics)];
    string[] sources = [.. incidents.Select(incident => incident.SourceObservations)];

    await context.Database.ExecuteSqlAsync($"""
      INSERT INTO market.observation_quarantine_incidents
        (id, attempt_id, market_id, category, observed_on, created_at,
          error_code, error_message, diagnostics, source_observations)
      SELECT id, attempt_id, market_id, category, observed_on, created_at,
              error_code, error_message, diagnostics, sources::jsonb
      FROM unnest({ids}, {attemptIds}, {marketIds}, {categories}, {dates},
                  {createdTimes}, {codes}, {messages}, {diagnostics}, {sources})
        AS incident(id, attempt_id, market_id, category, observed_on, created_at,
                    error_code, error_message, diagnostics, sources);
      """, cancellationToken);

    await transaction.CommitAsync(cancellationToken);
  }

  private static ObservationQuarantineIncidentDbEntity CreateDbEntity(
    ProductObservationFailure failure, Guid attemptId, DateTimeOffset createdAt
  ) {
    return new ObservationQuarantineIncidentDbEntity {
      Id = Guid.CreateVersion7(),
      AttemptId = attemptId,
      MarketId = failure.MarketId,
      Category = failure.Category,
      ObservedOn = failure.ObservedOn,
      CreatedAt = createdAt,
      ErrorCode = failure.Error is MarketDomainException marketError
        ? marketError.Code : failure.Error.GetType().FullName!,
      ErrorMessage = failure.Error.Message,
      Diagnostics = failure.Error.ToString(),
      SourceObservations = JsonSerializer.Serialize(failure.Sources,
        ObservationQuarantineJsonContext.Default.ImmutableArrayRawProductObservation)
    };
  }
}