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