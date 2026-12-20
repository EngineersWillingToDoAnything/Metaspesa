using Metaspesa.Database;
using Metaspesa.JobConsole.Jobs;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;
using YamlDotNet.RepresentationModel;

namespace Metaspesa.JobConsole.IntegrationTests;

public class MigrationJobTests : IAsyncLifetime {
  private readonly PostgreSqlContainer _database = new PostgreSqlBuilder("postgres:17-alpine").Build();

  public async ValueTask InitializeAsync() =>
    await _database.StartAsync(TestContext.Current.CancellationToken);

  public async ValueTask DisposeAsync() {
    await _database.DisposeAsync();
    GC.SuppressFinalize(this);
  }

  [Fact]
  public async Task ExecuteAsync_RejectsMigrationParameters() {
    var parameters = new YamlMappingNode { { "password", "secret" } };
    await Assert.ThrowsAsync<InvalidDataException>(() => ExecuteJobAsync(parameters));
  }

  [Fact]
  public async Task ExecuteAsync_AppliesPendingMigrationsOnce() {
    await ExecuteJobAsync();
    await ExecuteJobAsync();

    const string sql = """
      SELECT "MigrationId" FROM "__EFMigrationsHistory"
      WHERE "MigrationId" = '20261207202714_TrackLastObservedOn';
      """;
    DotNet.Testcontainers.Containers.ExecResult result = await _database.ExecScriptAsync(sql, TestContext.Current.CancellationToken);
    Assert.Equal(0, result.ExitCode);
    Assert.Contains("20261207202714_TrackLastObservedOn", result.Stdout, StringComparison.Ordinal);
  }

  [Theory]
  [InlineData("DELETE FROM \"__EFMigrationsHistory\" WHERE \"MigrationId\" = '20260912103320_InitialCreate'")]
  [InlineData("INSERT INTO \"__EFMigrationsHistory\" VALUES ('20990101000000_Unknown', '11.0.0')")]
  public async Task ExecuteAsync_RejectsInvalidHistory(string alterHistory) {
    await ExecuteJobAsync();
    Assert.Equal(0, (await _database.ExecScriptAsync(alterHistory, TestContext.Current.CancellationToken)).ExitCode);

    InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(() => ExecuteJobAsync());
    Assert.Contains("Invalid migration history", error.Message, StringComparison.Ordinal);
  }

  private async Task ExecuteJobAsync(YamlMappingNode? parameters = null) {
    var services = new ServiceCollection();
    services.AddLogging();
    const string key = "POSTGRES_CONNECTION_STRING";
    string? previous = Environment.GetEnvironmentVariable(key);
    try {
      Environment.SetEnvironmentVariable(key, _database.GetConnectionString());
      services.AddDatabase();
    } finally {
      Environment.SetEnvironmentVariable(key, previous);
    }
    services.AddScoped<MigrationHistory>();
    services.AddScoped<MigrationJob>();
    await using ServiceProvider provider = services.BuildServiceProvider();
    await using AsyncServiceScope scope = provider.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<MigrationJob>().ExecuteAsync(parameters ?? new YamlMappingNode());
  }
}