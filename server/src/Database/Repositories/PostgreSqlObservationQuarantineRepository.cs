using System.Text.Json;
using Metaspesa.Application.Abstractions.Markets;
using Metaspesa.Database.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Metaspesa.Database.Repositories;

internal sealed class PostgreSqlObservationQuarantineRepository(
  MainContext context
) : IObservationQuarantineRepository {
  public async Task SaveBatchAsync(
    IReadOnlyCollection<QuarantinedProductObservation> incidents,
    CancellationToken cancellationToken
  ) {
    ArgumentNullException.ThrowIfNull(incidents);

    if (incidents.Count == 0) { return; }

    Guid[] ids = [.. incidents.Select(incident => incident.Id)];
    Guid[] marketIds = [.. incidents.Select(incident => incident.MarketId)];
    string[] categories = [.. incidents.Select(incident => incident.Category)];
    DateOnly[] dates = [.. incidents.Select(incident => incident.ObservedOn)];
    string[] codes = [.. incidents.Select(incident => incident.ErrorCode)];
    string[] messages = [.. incidents.Select(incident => incident.ErrorMessage)];
    string[] diagnostics = [.. incidents.Select(incident => incident.Diagnostics)];
    string[] sources = [.. incidents.Select(incident => JsonSerializer.Serialize(
      incident.Sources,
      ObservationQuarantineJsonContext.Default.ImmutableArrayRawProductObservation))
    ];
    DateTimeOffset?[] replayTimes = [.. incidents.Select(incident => incident.ReplayTime)];
    DateTimeOffset?[] resolvedTimes = [.. incidents.Select(incident => incident.ResolvedAt)];

    await using IDbContextTransaction transaction = await context.Database
      .BeginTransactionAsync(cancellationToken);
    await context.Database.ExecuteSqlAsync($"""
      INSERT INTO market.observation_quarantine_incidents AS incident
        (id, market_id, category, observed_on, error_code, error_message, diagnostics, source_observations, replay_time, resolved_at)
      SELECT id, market_id, category, observed_on, code, message, diagnostics, sources::jsonb, replay_time, resolved_at
      FROM unnest({ids}, {marketIds}, {categories}, {dates}, {codes}, {messages}, {diagnostics}, {sources}, {replayTimes}, {resolvedTimes})
        AS incoming(id, market_id, category, observed_on, code, message, diagnostics, sources, replay_time, resolved_at)
      ON CONFLICT (id) DO UPDATE
      SET error_code = EXCLUDED.error_code,
          error_message = EXCLUDED.error_message,
          diagnostics = EXCLUDED.diagnostics,
          replay_time = EXCLUDED.replay_time,
          resolved_at = EXCLUDED.resolved_at
      WHERE incident.resolved_at IS NULL AND EXCLUDED.replay_time IS NOT NULL;
      """, cancellationToken);
    await transaction.CommitAsync(cancellationToken);
  }

  public async Task<IReadOnlyCollection<QuarantinedProductObservation>> GetUnresolvedAsync(
    DateOnly observedOn, CancellationToken cancellationToken
  ) {
    ObservationQuarantineIncidentDbEntity[] incidents = await context.ObservationQuarantineIncidents
      .AsNoTracking()
      .Where(incident =>
        incident.ObservedOn == observedOn &&
        incident.ResolvedAt == null)
      .OrderBy(incident => incident.MarketId)
        .ThenBy(incident => incident.Id)
      .ToArrayAsync(cancellationToken);

    return [.. incidents.Select(incident => new QuarantinedProductObservation(
      incident.Id,
      incident.MarketId,
      incident.Category,
      incident.ObservedOn,
      JsonSerializer.Deserialize(incident.SourceObservations,
        ObservationQuarantineJsonContext.Default.ImmutableArrayRawProductObservation),
      incident.ErrorCode,
      incident.ErrorMessage,
      incident.Diagnostics,
      incident.ReplayTime,
      incident.ResolvedAt))
    ];
  }

  public async Task<DateOnly?> GetEarliestUnresolvedDateAsync(
    CancellationToken cancellationToken
  ) {
    return await context.ObservationQuarantineIncidents
      .Where(incident => incident.ResolvedAt == null)
      .MinAsync(incident => (DateOnly?)incident.ObservedOn, cancellationToken);
  }
}