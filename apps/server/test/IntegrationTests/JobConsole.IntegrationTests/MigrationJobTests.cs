using Metaspesa.JobConsole.Jobs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using YamlDotNet.RepresentationModel;

namespace Metaspesa.JobConsole.IntegrationTests;

public class MigrationJobTests : IAsyncLifetime {
  private readonly JobDatabase _database = new();

  public ValueTask InitializeAsync() => _database.InitializeAsync();

  public async ValueTask DisposeAsync() {
    await _database.DisposeAsync();
    GC.SuppressFinalize(this);
  }

  [Fact]
  public async Task ExecuteAsync_RejectsUnsupportedConnectionSettingsAsConfigurationErrors() {
    _database.Context.Database.SetConnectionString(
      "Host=127.0.0.1;Database=test;Username=test;Target Session Attributes=read-write");
    InvalidDataException error = await Assert.ThrowsAsync<InvalidDataException>(
      () => CreateJob().ExecuteAsync(new YamlMappingNode()));
    Assert.Contains("POSTGRES_CONNECTION_STRING", error.Message, StringComparison.Ordinal);
  }

  [Fact]
  public async Task ExecuteAsync_RejectsUnknownHistoryInsertedDuringMigration() {
    CancellationToken token = TestContext.Current.CancellationToken;
    await _database.Context.Database.MigrateAsync("20260912103320_InitialCreate", token);
    await _database.Context.Database.ExecuteSqlRawAsync("""
      CREATE FUNCTION add_unknown_migration() RETURNS trigger LANGUAGE plpgsql AS $$
      BEGIN
        INSERT INTO "__EFMigrationsHistory" VALUES ('20990101000000_Unknown', '11.0.0');
        RETURN NEW;
      END $$;
      CREATE TRIGGER change_history AFTER INSERT ON "__EFMigrationsHistory"
      FOR EACH ROW WHEN (NEW."MigrationId" = '20260925211912_UseUuidV7Ids')
      EXECUTE FUNCTION add_unknown_migration();
      """, token);

    InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(
      () => CreateJob().ExecuteAsync(new YamlMappingNode()));
    Assert.Contains("Invalid migration history", error.Message, StringComparison.Ordinal);
  }

  [Fact]
  public async Task ExecuteAsync_RejectsMigrationParameters() {
    var parameters = new YamlMappingNode { { "password", "secret" } };
    MigrationJob job = CreateJob();
    await Assert.ThrowsAsync<InvalidDataException>(() => job.ExecuteAsync(parameters));
    Assert.Empty(await _database.Context.Database.GetAppliedMigrationsAsync(TestContext.Current.CancellationToken));
  }

  [Fact]
  public async Task ExecuteAsync_AppliesAllPendingMigrationsOnce() {
    string[] expected = [.. _database.Context.Database.GetMigrations()];
    Assert.NotEmpty(expected);

    await CreateJob().ExecuteAsync(new YamlMappingNode());
    Assert.Equal(expected, await _database.Context.Database.GetAppliedMigrationsAsync(TestContext.Current.CancellationToken));

    await CreateJob().ExecuteAsync(new YamlMappingNode());
    Assert.Equal(expected, await _database.Context.Database.GetAppliedMigrationsAsync(TestContext.Current.CancellationToken));
  }

  private MigrationJob CreateJob() =>
    new(_database.Context, new MigrationHistory(_database.Context), NullLogger<MigrationJob>.Instance);
}