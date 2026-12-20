using Microsoft.EntityFrameworkCore;

namespace Metaspesa.JobConsole.IntegrationTests;

public class MigrationHistoryTests {
  [Theory]
  [InlineData("DELETE FROM \"__EFMigrationsHistory\" WHERE \"MigrationId\" = '20260912103320_InitialCreate'")]
  [InlineData("INSERT INTO \"__EFMigrationsHistory\" VALUES ('20990101000000_Unknown', '11.0.0')")]
  public async Task ValidateAsync_RejectsInvalidHistory(string alterHistory) {
    await using var database = new JobDatabase();
    await database.InitializeAsync();
    CancellationToken token = TestContext.Current.CancellationToken;
    await database.Context.Database.MigrateAsync(token);
    await database.Context.Database.ExecuteSqlRawAsync(alterHistory, token);

    var history = new MigrationHistory(database.Context);
    InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(history.ValidateAsync);
    Assert.Contains("Invalid migration history", error.Message, StringComparison.Ordinal);
  }
}