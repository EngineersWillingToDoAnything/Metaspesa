using Metaspesa.Database.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Metaspesa.JobConsole.IntegrationTests;

public class MigrationHistoryTests {
  [Theory]
  [InlineData("20261228191408_RemoveTemporaryShoppingLists")]
  [InlineData("20261231143136_AddShoppingListInvitations")]
  public async Task AppearanceMigration_BackfillsExistingLists(string priorMigration) {
    // Arrange
    await using var database = new JobDatabase();
    await database.InitializeAsync();
    CancellationToken token = TestContext.Current.CancellationToken;
    await database.Context.Database.MigrateAsync(priorMigration, token);
    var existingId = Guid.CreateVersion7();
    await database.Context.Database.ExecuteSqlAsync($"""
      INSERT INTO shopping.shopping_lists (id, name) VALUES ({existingId}, 'Before upgrade');
      """, token);

    // Act
    await database.Context.Database.MigrateAsync(token);
    ShoppingListDbEntity list = await database.Context.ShoppingLists.SingleAsync(row => row.Id == existingId, token);

    // Assert
    Assert.Equal(("cart", "green"), (list.Icon, list.Color));
  }

  [Fact]
  public async Task AppearanceMigration_RequiresAppearanceForNewRows() {
    // Arrange
    await using var database = new JobDatabase();
    await database.InitializeAsync();
    CancellationToken token = TestContext.Current.CancellationToken;
    await database.Context.Database.MigrateAsync(token);
    var newId = Guid.CreateVersion7();

    // Act
    Exception? failure = await Record.ExceptionAsync(() => database.Context.Database.ExecuteSqlAsync($"""
      INSERT INTO shopping.shopping_lists (id, name) VALUES ({newId}, 'Missing appearance');
      """, token));

    // Assert
    Assert.Equal(PostgresErrorCodes.NotNullViolation, (failure as PostgresException)?.SqlState);
  }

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