using Metaspesa.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using YamlDotNet.RepresentationModel;

namespace Metaspesa.JobConsole.Jobs;

internal sealed partial class MigrationJob(
  MainContext database,
  MigrationHistory history,
  ILogger<MigrationJob> logger
) : IJob {
  public async Task ExecuteAsync(YamlMappingNode parameters) {
    if (parameters.Children.Count != 0) {
      throw new InvalidDataException("Migration expects an empty params mapping.");
    }

    try {
      await history.ValidateAsync();
      await database.Database.MigrateAsync();
      await history.VerifyCompleteAsync();
      LogCompleted();
    } catch (PostgresException ex) {
      throw new InvalidOperationException(
        $"Migration failed (SQLSTATE {ex.SqlState}): {ex.MessageText}", ex);
    } catch (Exception ex) when (ex is NpgsqlException or TimeoutException) {
      throw new InvalidOperationException(
        "Migration failed. Check database connectivity and credentials.", ex);
    } catch (Exception ex) when (
      ex is ArgumentException or NotSupportedException
    ) {
      throw new InvalidDataException(
        "Invalid POSTGRES_CONNECTION_STRING.", ex);
    }
  }

  [LoggerMessage(
    LogLevel.Information,
    "Database migrations completed.")]
  private partial void LogCompleted();
}