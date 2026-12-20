using Metaspesa.Database;
using Microsoft.EntityFrameworkCore;

namespace Metaspesa.JobConsole;

internal sealed class MigrationHistory(MainContext database) {
  internal async Task ValidateAsync() {
    IEnumerable<string> known = database.Database.GetMigrations();
    string[] applied = [.. await database.Database.GetAppliedMigrationsAsync()];
    if (!applied.SequenceEqual(known.Take(applied.Length), StringComparer.Ordinal)) {
      throw new InvalidOperationException(
        "Invalid migration history. Expected an unbroken prefix of this release's migrations.");
    }
  }
}