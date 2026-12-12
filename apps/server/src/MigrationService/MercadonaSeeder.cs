using Metaspesa.Database;
using Metaspesa.Domain.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Metaspesa.MigrationService;

internal sealed class MercadonaSeeder(MainContext context) {
  internal async Task SeedAsync(CancellationToken cancellationToken) {
    IConfigurationRoot settings = new ConfigurationBuilder()
      .SetBasePath(AppContext.BaseDirectory)
      .AddJsonFile("catalogue-settings.json")
      .Build();
    string[] brands = settings.GetSection("ProductProcessing:KnownBrands")
      .Get<string[]>() ?? throw new InvalidOperationException("Catalogue brands are missing.");

    IExecutionStrategy strategy = context.Database.CreateExecutionStrategy();
    await strategy.ExecuteAsync(async () => {
      await using IDbContextTransaction transaction =
        await context.Database.BeginTransactionAsync(cancellationToken);

      const string Market = "Mercadona";
      await context.Database.ExecuteSqlAsync($"""
        INSERT INTO market.super_markets (id, name)
        VALUES ({Uid.Create()}, {Market})
        ON CONFLICT (name) DO NOTHING
        """, cancellationToken);

      foreach (string brand in brands) {
        await context.Database.ExecuteSqlAsync($"""
          INSERT INTO market.product_brands (id, name)
          VALUES ({Uid.Create()}, {brand})
          ON CONFLICT (name) DO NOTHING
          """, cancellationToken);
      }

      await transaction.CommitAsync(cancellationToken);
    });
  }
}