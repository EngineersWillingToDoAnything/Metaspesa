using Metaspesa.Database;
using Metaspesa.Database.Entities;
using Metaspesa.Domain.SharedKernel;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Metaspesa.MigrationService;

internal sealed class IntegrationSeeder(MainContext context, IConfiguration configuration) {
  private const string CatalogAdminUsername = "integration_catalog_admin";
  private static readonly DateOnly ObservedOn =
    new(2026, 1, 1);

  private static readonly Fixture[] Fixtures = [
    new("Integration Market A", "Integration Milk 1L", 1000m, "ml", 1.25m),
    new("Integration Market A", "Integration Bread", 1m, "unit", 2.10m),
    new("Integration Market B", "Integration Pasta", 1000m, "g", 3.40m),
    new("Integration Market A", "Harvest %_ Oats", 1m, "unit", 2m, "Field Notes"),
    new("Integration Market B", "Harvest %_ Oats", 500m, "ml", 1.20m, "Harvest %_"),
    new("Integration Market A", "Rolled Oats", 500m, "g", 2.40m, "Harvest %_"),
    new("Integration Market A", "Harvest xx Oats", 1m, "unit", 2m, "Field Notes"),
    .. Enumerable.Range(1, 25).Select(number => new Fixture(
      number == 25 ? "Integration Market B" : "Integration Market A",
      $"Paging {number:D2}", 1m, "unit", 1m, "Catalogue Paging")),
  ];

  internal async Task SeedAsync(CancellationToken cancellationToken) {
    IExecutionStrategy strategy = context.Database.CreateExecutionStrategy();
    await strategy.ExecuteAsync(async () => {
      await using IDbContextTransaction transaction =
        await context.Database.BeginTransactionAsync(cancellationToken);
      // Keep concurrent seed invocations from racing on the same natural keys.
      await context.Database.ExecuteSqlRawAsync(
        "SELECT pg_advisory_xact_lock(74203692)", cancellationToken);

      foreach (Fixture fixture in Fixtures) {
        await SeedFixtureAsync(fixture, cancellationToken);
      }

      await SeedCatalogAdminAsync(cancellationToken);
      await transaction.CommitAsync(cancellationToken);
    });
  }

  private async Task SeedCatalogAdminAsync(CancellationToken cancellationToken) {
    string? password = configuration["INTEGRATION_CATALOG_ADMIN_PASSWORD"];
    if (string.IsNullOrWhiteSpace(password) || await context.Users.AnyAsync(
      user => user.Username == CatalogAdminUsername, cancellationToken)) {
      return;
    }

    context.Users.Add(new UserDbEntity {
      Uid = Uid.Create(),
      Username = CatalogAdminUsername,
      DisplayName = "Integration Catalog Admin",
      EncryptedPassword = new PasswordHasher<string>().HashPassword(CatalogAdminUsername, password),
      RoleId = UserRoleIds.CatalogAdmin,
    });
    await context.SaveChangesAsync(cancellationToken);
  }

  private async Task SeedFixtureAsync(Fixture fixture, CancellationToken cancellationToken) {
    MarketDbEntity? market = await context.SuperMarkets.SingleOrDefaultAsync(
      value => value.Name == fixture.Market, cancellationToken);
    if (market is null) {
      market = new MarketDbEntity {
        Id = Uid.Create(),
        Name = fixture.Market,
      };
      context.SuperMarkets.Add(market);
    }

    BrandDbEntity? brand = await context.ProductBrands.SingleOrDefaultAsync(
      value => value.Name == fixture.Brand, cancellationToken);
    if (brand is null) {
      brand = new BrandDbEntity {
        Id = Uid.Create(),
        Name = fixture.Brand,
      };
      context.ProductBrands.Add(brand);
    }

    await context.SaveChangesAsync(cancellationToken);

    ProductDbEntity? product = await context.Products.SingleOrDefaultAsync(
      value => value.Name == fixture.Product && value.SuperMarketId == market.Id &&
        value.BrandId == brand.Id, cancellationToken);
    if (product is null) {
      product = new ProductDbEntity {
        Id = Uid.Create(),
        Name = fixture.Product, SuperMarketId = market.Id, BrandId = brand.Id,
      };
      context.Products.Add(product);
      await context.SaveChangesAsync(cancellationToken);
    }

    ProductFormatDbEntity? format = await context.ProductFormats.SingleOrDefaultAsync(
      value => value.ProductId == product.Id && value.Quantity == fixture.Quantity &&
        value.UnitOfMeasure == fixture.UnitOfMeasure, cancellationToken);
    if (format is null) {
      format = new ProductFormatDbEntity {
        Id = Uid.Create(),
        ProductId = product.Id, Quantity = fixture.Quantity,
        UnitOfMeasure = fixture.UnitOfMeasure, ImageUrl = "",
        LastObservedOn = ObservedOn,
      };
      context.ProductFormats.Add(format);
      await context.SaveChangesAsync(cancellationToken);
    }

    List<PriceSnapshotDbEntity> snapshots = await context.PriceSnapshots
      .Where(value => value.ProductFormatId == format.Id && value.ObservedOn == ObservedOn)
      .ToListAsync(cancellationToken);
    if (snapshots.Any(value => value.PriceAmount != fixture.Price ||
      value.CurrencyCode != "EUR")) {
      throw new InvalidOperationException(
        $"Integration fixture price conflicts with existing snapshot for '{fixture.Product}'.");
    }

    if (snapshots.Count == 0) {
      context.PriceSnapshots.Add(new PriceSnapshotDbEntity {
        Id = Uid.Create(),
        ProductFormatId = format.Id, PriceAmount = fixture.Price,
        CurrencyCode = "EUR", ObservedOn = ObservedOn,
      });
      await context.SaveChangesAsync(cancellationToken);
    }
  }

  private sealed record Fixture(
    string Market, string Product, decimal Quantity,
    string UnitOfMeasure, decimal Price, string Brand = "Integration Brand");
}