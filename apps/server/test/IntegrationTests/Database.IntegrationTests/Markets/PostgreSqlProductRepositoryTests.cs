using System.Data.Common;
using Metaspesa.Application.Abstractions.Core;
using Metaspesa.Application.Abstractions.Markets;
using Metaspesa.Application.Shopping;
using Metaspesa.Database.Entities;
using Metaspesa.Database.Repositories;
using Metaspesa.Domain.Markets;
using Metaspesa.Domain.Markets.Errors;
using Metaspesa.Domain.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace Metaspesa.Database.IntegrationTests.Markets;

[Collection("Database")]
public class PostgreSqlProductRepositoryTests : IAsyncLifetime {
  private readonly DatabaseFixture _fixture;
  private readonly MainContext _context;
  private readonly PostgreSqlProductRepository _productRepository;

  public PostgreSqlProductRepositoryTests(DatabaseFixture fixture) {
    _fixture = fixture;
    _context = fixture.CreateContext();
    _productRepository = new PostgreSqlProductRepository(_context);
  }

  public async ValueTask InitializeAsync() {
    CancellationToken cancellationToken = TestContext.Current.CancellationToken;
    await _fixture.DeleteShoppingProductReferencesAsync(cancellationToken);
    await _context.PriceSnapshots.ExecuteDeleteAsync(cancellationToken);
    await _context.ProductFormats.ExecuteDeleteAsync(cancellationToken);
    await _context.Products.ExecuteDeleteAsync(cancellationToken);
    await _context.ProductBrands.ExecuteDeleteAsync(cancellationToken);
    await _context.SuperMarkets.ExecuteDeleteAsync(cancellationToken);
  }

  public async ValueTask DisposeAsync() {
    await _context.DisposeAsync();
    GC.SuppressFinalize(this);
  }

  [Fact]
  public async Task Repository_ExcludesProductWithoutSnapshot_FromCatalog() {
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Mercadona" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    _context.Products.Add(new ProductDbEntity { Id = Guid.CreateVersion7(), Name = "Milk", BrandId = brand.Id, SuperMarketId = market.Id });
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);

    PagedResult<CatalogProduct> result = await _productRepository.GetProductsAsync(
      new GetMarketProductsFilter(null, [], new Pagination(1, 24)), TestContext.Current.CancellationToken);

    Assert.Empty(result.Values);
  }

  [Fact]
  public async Task Repository_ProjectsLatestSnapshot_InCatalog() {
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Mercadona" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk",
      new DateOnly(2026, 7, 28),
      [new ProductFormatObservationParams(
        1, "l", 1.99m, new Uri("https://example.com/milk.png"))]);
    var product = Product.Create(observation);
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);

    Product loaded = (await _productRepository.GetByIdAsync(product.Id, TestContext.Current.CancellationToken))!;
    loaded.RegisterObservation(observation with {
      ObservedOn = observation.ObservedOn.AddDays(1),
      Formats = [new ProductFormatObservationParams(
        1, "l", 2.49m, new Uri("https://example.com/milk.png"))],
    });
    await _productRepository.SaveBatchAsync([loaded], TestContext.Current.CancellationToken);

    PagedResult<CatalogProduct> result = await _productRepository.GetProductsAsync(
      new GetMarketProductsFilter(null, [], new Pagination(1, 24)), TestContext.Current.CancellationToken);

    Assert.Equal(2.49m, result.Values.Single().Formats.Single().Price);
  }

  [Fact]
  public async Task Repository_ProjectsProductFormatIdentifier_InCatalog() {
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Mercadona" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk",
      new DateOnly(2026, 7, 28),
      [new ProductFormatObservationParams(1, "l", 1.99m, new Uri("https://example.com/milk.png"))]);
    var product = Product.Create(observation);
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);

    PagedResult<CatalogProduct> result = await _productRepository.GetProductsAsync(
      new GetMarketProductsFilter(null, [], new Pagination(1, 24)), TestContext.Current.CancellationToken);

    Assert.Equal(await ReadStoredFormatIdAsync(product), result.Values.Single().Formats.Single().Id);
  }

  [Fact]
  public async Task Repository_ProjectsProductIdentity_InCatalog() {
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Mercadona" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(market.Id, brand.Id, "Milk",
      new DateOnly(2026, 7, 28),
      [new ProductFormatObservationParams(1, "l", 1.99m, new Uri("https://example.com/milk.png"))]);
    var product = Product.Create(observation);
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);

    PagedResult<CatalogProduct> result = await _productRepository.GetProductsAsync(
      new GetMarketProductsFilter(null, [], new Pagination(1, 24)), TestContext.Current.CancellationToken);

    CatalogProduct actual = result.Values.Single();
    Assert.Equal(("Milk", "Brand", market.Id), (actual.Name, actual.Brand, actual.Market.Id));
  }

  [Fact]
  public async Task Repository_FiltersCatalogByName() {
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Mercadona" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(market.Id, brand.Id, "Milk",
      new DateOnly(2026, 7, 28),
      [new ProductFormatObservationParams(1, "l", 1.99m, new Uri("https://example.com/milk.png"))]);
    var product = Product.Create(observation);
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);

    var other = Product.Create(observation with { ProductName = "Yogurt" });
    await _productRepository.SaveBatchAsync([other], TestContext.Current.CancellationToken);

    PagedResult<CatalogProduct> result = await _productRepository.GetProductsAsync(
      new GetMarketProductsFilter("MIL", [], new Pagination(1, 24)), TestContext.Current.CancellationToken);

    Assert.Equal(product.Id.Value, result.Values.Single().Id);
  }

  [Fact]
  public async Task Repository_FiltersCatalogByBrand() {
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Mercadona" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(market.Id, brand.Id, "Milk",
      new DateOnly(2026, 7, 28),
      [new ProductFormatObservationParams(1, "l", 1.99m, new Uri("https://example.com/milk.png"))]);
    var product = Product.Create(observation);
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);

    var otherBrand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Other" };
    _context.Add(otherBrand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var other = Product.Create(observation with { BrandId = otherBrand.Id });
    await _productRepository.SaveBatchAsync([other], TestContext.Current.CancellationToken);

    PagedResult<CatalogProduct> result = await _productRepository.GetProductsAsync(
      new GetMarketProductsFilter("RAN", [], new Pagination(1, 24)), TestContext.Current.CancellationToken);

    Assert.Equal(product.Id.Value, result.Values.Single().Id);
  }

  [Fact]
  public async Task Repository_FiltersCatalogByMarket() {
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Mercadona" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(market.Id, brand.Id, "Milk",
      new DateOnly(2026, 7, 28),
      [new ProductFormatObservationParams(1, "l", 1.99m, new Uri("https://example.com/milk.png"))]);
    var product = Product.Create(observation);
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);

    var otherMarket = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Other" };
    _context.Add(otherMarket);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var other = Product.Create(observation with { MarketId = otherMarket.Id });
    await _productRepository.SaveBatchAsync([other], TestContext.Current.CancellationToken);

    PagedResult<CatalogProduct> result = await _productRepository.GetProductsAsync(
      new GetMarketProductsFilter(null, [MarketId.Create(market.Id)], new Pagination(1, 24)), TestContext.Current.CancellationToken);

    Assert.Equal(product.Id.Value, result.Values.Single().Id);
  }

  [Fact]
  public async Task Repository_ReturnsEmptyPageForMissingMarket() {
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Mercadona" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(market.Id, brand.Id, "Milk",
      new DateOnly(2026, 7, 28),
      [new ProductFormatObservationParams(1, "l", 1.99m, new Uri("https://example.com/milk.png"))]);
    var product = Product.Create(observation);
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);

    PagedResult<CatalogProduct> result = await _productRepository.GetProductsAsync(
      new GetMarketProductsFilter(null, [MarketId.Create(Guid.CreateVersion7())], new Pagination(1, 24)), TestContext.Current.CancellationToken);

    Assert.Empty(result.Values);
  }

  [Fact]
  public async Task Repository_PaginatesProducts() {
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Mercadona" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(market.Id, brand.Id, "Milk",
      new DateOnly(2026, 7, 28),
      [new ProductFormatObservationParams(1, "l", 1.99m, new Uri("https://example.com/milk.png"))]);
    var product = Product.Create(observation);
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);

    var other = Product.Create(observation with {
      ProductName = "Yogurt",
      Formats = [new ProductFormatObservationParams(1, "l", 2.49m, new Uri("https://example.com/yogurt.png"))]
    });
    await _productRepository.SaveBatchAsync([other], TestContext.Current.CancellationToken);

    PagedResult<CatalogProduct> result = await _productRepository.GetProductsAsync(
      new GetMarketProductsFilter(null, [], new Pagination(2, 1)), TestContext.Current.CancellationToken);

    Assert.Equal(other.Id.Value, result.Values.Single().Id);
  }

  [Fact]
  public async Task Repository_PreservesTotalCountAcrossPages() {
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Mercadona" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(market.Id, brand.Id, "Milk",
      new DateOnly(2026, 7, 28),
      [new ProductFormatObservationParams(1, "l", 1.99m, new Uri("https://example.com/milk.png"))]);
    var product = Product.Create(observation);
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);

    var other = Product.Create(observation with {
      ProductName = "Yogurt",
      Formats = [new ProductFormatObservationParams(1, "l", 2.49m, new Uri("https://example.com/yogurt.png"))]
    });
    await _productRepository.SaveBatchAsync([other], TestContext.Current.CancellationToken);

    PagedResult<CatalogProduct> result = await _productRepository.GetProductsAsync(
      new GetMarketProductsFilter(null, [], new Pagination(2, 1)), TestContext.Current.CancellationToken);

    Assert.Equal(2, result.TotalCount);
  }

  [Theory]
  [InlineData(CatalogSort.PriceAsc)]
  [InlineData(CatalogSort.PriceDesc)]
  public async Task Repository_SortsByLatestPrice(CatalogSort sort) {
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Mercadona" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(market.Id, brand.Id, "Milk",
      new DateOnly(2026, 7, 28),
      [new ProductFormatObservationParams(1, "l", 1.99m, new Uri("https://example.com/milk.png"))]);
    var product = Product.Create(observation);
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);

    var other = Product.Create(observation with {
      ProductName = "Yogurt",
      Formats = [new ProductFormatObservationParams(1, "l", 2.49m, new Uri("https://example.com/yogurt.png"))]
    });
    await _productRepository.SaveBatchAsync([other], TestContext.Current.CancellationToken);
    Product loaded = (await _productRepository.GetByIdAsync(product.Id, TestContext.Current.CancellationToken))!;
    loaded.RegisterObservation(observation with {
      ObservedOn = observation.ObservedOn.AddDays(1),
      Formats = [new ProductFormatObservationParams(1, "l", 3.49m, new Uri("https://example.com/milk.png"))],
    });
    await _productRepository.SaveBatchAsync([loaded], TestContext.Current.CancellationToken);

    PagedResult<CatalogProduct> result = await _productRepository.GetProductsAsync(
      new GetMarketProductsFilter(null, [], new Pagination(1, 1), sort), TestContext.Current.CancellationToken);

    Assert.Equal(sort == CatalogSort.PriceAsc ? other.Id.Value : product.Id.Value, result.Values.Single().Id);
  }

  [Fact]
  public async Task CheckFormatsExistsAsync_ReturnsTrue_WhenAllFormatsExist() {
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Mercadona" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(market.Id, brand.Id, "Milk",
      new DateOnly(2026, 7, 28),
      [new ProductFormatObservationParams(1, "l", 1.99m, new Uri("https://example.com/milk.png"))]);
    var product = Product.Create(observation);
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);

    bool result = await _productRepository.CheckFormatsExistAsync(
      [await ReadStoredFormatIdAsync(product)], TestContext.Current.CancellationToken);

    Assert.True(result);
  }

  [Fact]
  public async Task CheckFormatsExistsAsync_ReturnsFalse_WhenAnyFormatIsMissing() {
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Mercadona" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(market.Id, brand.Id, "Milk",
      new DateOnly(2026, 7, 28),
      [new ProductFormatObservationParams(1, "l", 1.99m, new Uri("https://example.com/milk.png"))]);
    var product = Product.Create(observation);
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);

    bool result = await _productRepository.CheckFormatsExistAsync(
      [await ReadStoredFormatIdAsync(product), Guid.CreateVersion7()], TestContext.Current.CancellationToken);

    Assert.False(result);
  }

  [Fact]
  public async Task CheckFormatsExistsAsync_ReturnsTrue_WhenFormatIdsRepeat() {
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Mercadona" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(market.Id, brand.Id, "Milk",
      new DateOnly(2026, 7, 28),
      [new ProductFormatObservationParams(1, "l", 1.99m, new Uri("https://example.com/milk.png"))]);
    var product = Product.Create(observation);
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);

    bool result = await _productRepository.CheckFormatsExistAsync(
      [await ReadStoredFormatIdAsync(product), await ReadStoredFormatIdAsync(product)], TestContext.Current.CancellationToken);

    Assert.True(result);
  }

  [Fact]
  public async Task CheckFormatsExistsAsync_ReturnsTrue_WhenNoFormatsRequested() {


    bool result = await _productRepository.CheckFormatsExistAsync([], TestContext.Current.CancellationToken);

    Assert.True(result);
  }

  [Theory]
  [InlineData("kg")]
  [InlineData("ML")]
  [InlineData("box")]
  [InlineData("")]
  public async Task Database_RejectsNonCanonicalUnitCode(string code) {
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Mercadona" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(market.Id, brand.Id, "Milk",
      new DateOnly(2026, 7, 28),
      [new ProductFormatObservationParams(1, "l", 1.99m, new Uri("https://example.com/milk.png"))]);
    var product = Product.Create(observation);
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);

    Task action() => _context.Database.ExecuteSqlAsync(
      $"UPDATE market.product_formats SET unit_of_measure = {code}", TestContext.Current.CancellationToken);

    PostgresException error = await Assert.ThrowsAsync<PostgresException>(action);
    Assert.Equal("chk_product_format_unit_of_measure", error.ConstraintName);
  }


  [Fact]
  public async Task SaveBatchAsync_PreservesProductId() {
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", new DateOnly(2026, 7, 28),
      [new ProductFormatObservationParams(1, "l", 1.99m, new Uri("https://example.com/milk.png"))]);
    var product = Product.Create(observation);

    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);
    Guid actual = await _context.Products.Select(value => value.Id).SingleAsync(TestContext.Current.CancellationToken);

    Assert.Equal(product.Id.Value, actual);
  }

  [Fact]
  public async Task SaveBatchAsync_PersistsVersion7FormatId() {
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", new DateOnly(2026, 7, 28),
      [new ProductFormatObservationParams(1, "l", 1.99m, new Uri("https://example.com/milk.png"))]);
    var product = Product.Create(observation);

    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);
    Guid actual = await _context.ProductFormats.Select(value => value.Id).SingleAsync(TestContext.Current.CancellationToken);

    Assert.Equal(7, actual.Version);
  }

  [Fact]
  public async Task SaveBatchAsync_PersistsVersion7SnapshotId() {
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", new DateOnly(2026, 7, 28),
      [new ProductFormatObservationParams(1, "l", 1.99m, new Uri("https://example.com/milk.png"))]);
    var product = Product.Create(observation);

    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);
    Guid actual = await _context.PriceSnapshots.Select(value => value.Id).SingleAsync(TestContext.Current.CancellationToken);

    Assert.Equal(7, actual.Version);
  }

  [Fact]
  public async Task SaveBatchAsync_PersistsSnapshotPrice() {
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", new DateOnly(2026, 7, 28),
      [new ProductFormatObservationParams(1, "l", 1.99m, new Uri("https://example.com/milk.png"))]);
    var product = Product.Create(observation);

    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);
    decimal actual = await _context.PriceSnapshots.Select(value => value.PriceAmount).SingleAsync(TestContext.Current.CancellationToken);

    Assert.Equal(observation.Formats.Single().Price, actual);
  }

  [Fact]
  public async Task SaveBatchAsync_PersistsSnapshotDate() {
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", new DateOnly(2026, 7, 28),
      [new ProductFormatObservationParams(1, "l", 1.99m, new Uri("https://example.com/milk.png"))]);
    var product = Product.Create(observation);

    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);
    DateOnly actual = await _context.PriceSnapshots.Select(value => value.ObservedOn).SingleAsync(TestContext.Current.CancellationToken);

    Assert.Equal(new DateOnly(2026, 7, 28), actual);
  }

  [Fact]
  public async Task SaveBatchAsync_DoesNotFlushUnrelatedTrackedChanges() {
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", new DateOnly(2026, 7, 28),
      [new ProductFormatObservationParams(1, "l", 1.99m, new Uri("https://example.com/milk.png"))]);
    var product = Product.Create(observation);
    brand.Name = "Unflushed";

    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);
    string actual = await _context.ProductBrands.AsNoTracking().Select(value => value.Name).SingleAsync(TestContext.Current.CancellationToken);

    Assert.Equal("Brand", actual);
  }

  [Fact]
  public async Task SaveBatchAsync_AppendsChangedSnapshotWithoutRewritingHistory() {
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", new DateOnly(2026, 7, 28),
      [new ProductFormatObservationParams(1, "l", 1.99m, new Uri("https://example.com/milk.png"))]);
    var product = Product.Create(observation);
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);
    Product aggregate = (await _productRepository.GetByIdAsync(product.Id, TestContext.Current.CancellationToken))!;
    Guid initialId = await ReadStoredSnapshotIdAsync(product);
    aggregate.RegisterObservation(observation with {
      ObservedOn = observation.ObservedOn.AddDays(1),
      Formats = [new ProductFormatObservationParams(1, "l", 2.49m, new Uri("https://example.com/new.png"))],
    });

    await _productRepository.SaveBatchAsync([aggregate], TestContext.Current.CancellationToken);
    PriceSnapshotDbEntity[] snapshots = await _context.PriceSnapshots.AsNoTracking()
      .OrderBy(value => value.ObservedOn).ToArrayAsync(TestContext.Current.CancellationToken);

    Assert.Collection(snapshots,
      first => Assert.Equal(initialId, first.Id),
      latest => Assert.Equal((2.49m, observation.ObservedOn.AddDays(1)), (latest.PriceAmount, latest.ObservedOn)));
  }

  [Fact]
  public async Task SaveBatchAsync_DoesNotRewriteExistingProductName() {
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", new DateOnly(2026, 7, 28),
      [new ProductFormatObservationParams(1, "l", 1.99m, new Uri("https://example.com/milk.png"))]);
    var product = Product.Create(observation);
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);
    Product aggregate = (await _productRepository.GetByIdAsync(product.Id, TestContext.Current.CancellationToken))!;
    aggregate.RegisterObservation(observation with {
      ObservedOn = observation.ObservedOn.AddDays(1),
      Formats = [new ProductFormatObservationParams(1, "l", 2.49m, new Uri("https://example.com/new.png"))],
    });

    await _productRepository.SaveBatchAsync([aggregate], TestContext.Current.CancellationToken);
    string actual = await _context.Products.Select(value => value.Name).SingleAsync(TestContext.Current.CancellationToken);

    Assert.Equal("Milk", actual);
  }

  [Fact]
  public async Task SaveBatchAsync_DoesNotPersistUnsavedFormatsOfExcludedProduct() {
    // Arrange
    CancellationToken cancellationToken = TestContext.Current.CancellationToken;
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(cancellationToken);
    var originalFormat = new ProductFormatObservationParams(
      1, "l", 1.99m, new Uri("https://example.com/milk.png"));
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", new DateOnly(2026, 7, 28), [originalFormat]);
    var product = Product.Create(observation);
    await _productRepository.SaveBatchAsync([product], cancellationToken);
    var identity = ProductIdentity.Create(market.Id, brand.Id, observation.ProductName);
    IReadOnlyDictionary<ProductIdentity, Product> loaded = await _productRepository
      .GetBatchAsync([identity], cancellationToken);
    Product excluded = loaded[identity];
    excluded.RegisterObservation(observation with {
      Formats = [originalFormat with { Quantity = 2m }]
    });
    var valid = Product.Create(observation with { ProductName = "Bread" });

    // Act
    await _productRepository.SaveBatchAsync([valid], cancellationToken);
    await _context.SaveChangesAsync(cancellationToken);

    // Assert
    Product persisted = (await _productRepository.GetByIdAsync(product.Id, cancellationToken))!;
    Assert.Equal(1, persisted.CountFormats());
  }

  [Fact]
  public async Task SaveBatchAsync_DoesNotPersistUnsavedPriceOfExcludedProduct() {
    // Arrange
    CancellationToken cancellationToken = TestContext.Current.CancellationToken;
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(cancellationToken);
    var originalFormat = new ProductFormatObservationParams(
      1, "l", 1.99m, new Uri("https://example.com/milk.png"));
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", new DateOnly(2026, 7, 28), [originalFormat]);
    var product = Product.Create(observation);
    await _productRepository.SaveBatchAsync([product], cancellationToken);
    var identity = ProductIdentity.Create(market.Id, brand.Id, observation.ProductName);
    IReadOnlyDictionary<ProductIdentity, Product> loaded = await _productRepository
      .GetBatchAsync([identity], cancellationToken);
    Product excluded = loaded[identity];
    excluded.RegisterObservation(observation with {
      ObservedOn = observation.ObservedOn.AddDays(1),
      Formats = [originalFormat with { Price = 2.49m }]
    });
    var valid = Product.Create(observation with { ProductName = "Bread" });

    // Act
    await _productRepository.SaveBatchAsync([valid], cancellationToken);
    await _context.SaveChangesAsync(cancellationToken);

    // Assert
    Product persisted = (await _productRepository.GetByIdAsync(product.Id, cancellationToken))!;
    Assert.True(persisted.HasPriceObservation(originalFormat, observation.ObservedOn));
  }

  [Fact]
  public async Task SaveBatchAsync_DoesNotRewriteExistingFormatImage() {
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", new DateOnly(2026, 7, 28),
      [new ProductFormatObservationParams(1, "l", 1.99m, new Uri("https://example.com/milk.png"))]);
    var product = Product.Create(observation);
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);
    Product aggregate = (await _productRepository.GetByIdAsync(product.Id, TestContext.Current.CancellationToken))!;
    aggregate.RegisterObservation(observation with {
      ObservedOn = observation.ObservedOn.AddDays(1),
      Formats = [new ProductFormatObservationParams(1000, "ml", 2.49m, new Uri("https://example.com/new.png"))],
    });

    await _productRepository.SaveBatchAsync([aggregate], TestContext.Current.CancellationToken);
    string actual = await _context.ProductFormats.Select(value => value.ImageUrl).SingleAsync(TestContext.Current.CancellationToken);

    Assert.Equal("https://example.com/milk.png", actual);
  }

  [Fact]
  public async Task SaveBatchAsync_InsertsOnlyNewFormat() {
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", new DateOnly(2026, 7, 28),
      [new ProductFormatObservationParams(1, "l", 1.99m, new Uri("https://example.com/milk.png"))]);
    var product = Product.Create(observation);
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);
    Product aggregate = (await _productRepository.GetByIdAsync(product.Id, TestContext.Current.CancellationToken))!;
    aggregate.RegisterObservation(observation with {
      ObservedOn = observation.ObservedOn.AddDays(1),
      Formats = [new ProductFormatObservationParams(2, "l", 3.49m, new Uri("https://example.com/large.png"))],
    });

    await _productRepository.SaveBatchAsync([aggregate], TestContext.Current.CancellationToken);
    Guid[] actual = await _context.ProductFormats.OrderBy(value => value.Id).Select(value => value.Id).ToArrayAsync(TestContext.Current.CancellationToken);

    Assert.Equal(2, actual.Length);
  }

  [Fact]
  public async Task SaveBatchAsync_PersistsConfirmationDateWithoutPendingSnapshots() {
    // Arrange
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", new DateOnly(2026, 7, 28),
      [new ProductFormatObservationParams(1, "l", 1.99m, new Uri("https://example.com/milk.png"))]);
    var product = Product.Create(observation);
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);
    Product aggregate = (await _productRepository.GetByIdAsync(product.Id, TestContext.Current.CancellationToken))!;
    ProductObservationParams confirmation = observation with { ObservedOn = observation.ObservedOn.AddDays(1) };
    aggregate.RegisterObservation(confirmation);

    // Act
    await _productRepository.SaveBatchAsync([aggregate], TestContext.Current.CancellationToken);

    // Assert
    Assert.Equal(observation.ObservedOn.AddDays(1), await _context.ProductFormats
      .Select(format => format.LastObservedOn)
      .SingleAsync(TestContext.Current.CancellationToken));
  }

  [Fact]
  public async Task SaveBatchAsync_PreservesLatestConfirmationWhenSavingStaleProduct() {
    // Arrange
    CancellationToken cancellationToken = TestContext.Current.CancellationToken;
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", new DateOnly(2026, 7, 28),
      [new ProductFormatObservationParams(1, "l", 1.99m, new Uri("https://example.com/milk.png"))]);
    var product = Product.Create(observation);
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);
    Guid originalSnapshotId = await _context.PriceSnapshots.Select(snapshot => snapshot.Id).SingleAsync(cancellationToken);
    Product stale = (await _productRepository.GetByIdAsync(product.Id, cancellationToken))!;
    Product current = (await _productRepository.GetByIdAsync(product.Id, cancellationToken))!;
    ProductObservationParams confirmation = observation with { ObservedOn = observation.ObservedOn.AddDays(1) };
    current.RegisterObservation(confirmation);
    await _productRepository.SaveBatchAsync([current], cancellationToken);

    // Act
    await _productRepository.SaveBatchAsync([stale], cancellationToken);

    // Assert
    var stored = await _context.PriceSnapshots
      .Select(snapshot => new { snapshot.Id, snapshot.ProductFormat.LastObservedOn })
      .SingleAsync(cancellationToken);
    Assert.Equal(new { Id = originalSnapshotId, LastObservedOn = confirmation.ObservedOn }, stored);
  }

  [Fact]
  public async Task SaveBatchAsync_RejectsZeroPrice() {
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", new DateOnly(2026, 7, 28),
      [new ProductFormatObservationParams(1, "l", 1.99m, new Uri("https://example.com/milk.png"))]);
    var valid = Product.Create(observation);
    var invalid = Product.Create(observation with {
      ProductName = "Invalid price",
      Formats = [new ProductFormatObservationParams(1, "l", 0, new Uri("https://example.com/invalid.png"))],
    });

    Task action() => _productRepository.SaveBatchAsync([valid, invalid], TestContext.Current.CancellationToken);

    PostgresException error = await Assert.ThrowsAsync<PostgresException>(action);
    Assert.Equal("chk_price_snapshot_positive_price", error.ConstraintName);
  }

  [Fact]
  public async Task SaveBatchAsync_RollsBackProducts_WhenSnapshotInsertFails() {
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", new DateOnly(2026, 7, 28),
      [new ProductFormatObservationParams(1, "l", 1.99m, new Uri("https://example.com/milk.png"))]);
    var valid = Product.Create(observation);
    var invalid = Product.Create(observation with {
      ProductName = "Invalid price",
      Formats = [new ProductFormatObservationParams(1, "l", 0, new Uri("https://example.com/invalid.png"))],
    });

    _ = await Record.ExceptionAsync(() => _productRepository.SaveBatchAsync([valid, invalid], TestContext.Current.CancellationToken));
    int remaining = await _context.Products.CountAsync(TestContext.Current.CancellationToken);

    Assert.Equal(0, remaining);
  }

  [Fact]
  public async Task SaveBatchAsync_RollsBackProductFormats_WhenSnapshotInsertFails() {
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", new DateOnly(2026, 7, 28),
      [new ProductFormatObservationParams(1, "l", 1.99m, new Uri("https://example.com/milk.png"))]);
    var valid = Product.Create(observation);
    var invalid = Product.Create(observation with {
      ProductName = "Invalid price",
      Formats = [new ProductFormatObservationParams(1, "l", 0, new Uri("https://example.com/invalid.png"))],
    });

    _ = await Record.ExceptionAsync(() => _productRepository.SaveBatchAsync([valid, invalid], TestContext.Current.CancellationToken));
    int remaining = await _context.ProductFormats.CountAsync(TestContext.Current.CancellationToken);

    Assert.Equal(0, remaining);
  }

  [Fact]
  public async Task SaveBatchAsync_RollsBackPriceSnapshots_WhenSnapshotInsertFails() {
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", new DateOnly(2026, 7, 28),
      [new ProductFormatObservationParams(1, "l", 1.99m, new Uri("https://example.com/milk.png"))]);
    var valid = Product.Create(observation);
    var invalid = Product.Create(observation with {
      ProductName = "Invalid price",
      Formats = [new ProductFormatObservationParams(1, "l", 0, new Uri("https://example.com/invalid.png"))],
    });

    _ = await Record.ExceptionAsync(() => _productRepository.SaveBatchAsync([valid, invalid], TestContext.Current.CancellationToken));
    int remaining = await _context.PriceSnapshots.CountAsync(TestContext.Current.CancellationToken);

    Assert.Equal(0, remaining);
  }

  [Fact]
  public async Task SaveBatchAsync_RejectsDuplicateIdentity() {
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", new DateOnly(2026, 7, 28),
      [new ProductFormatObservationParams(1, "l", 1.99m, new Uri("https://example.com/milk.png"))]);
    var product = Product.Create(observation);
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);
    var duplicate = Product.Create(observation with { ProductName = "MILK" });

    Task action() => _productRepository.SaveBatchAsync([duplicate], TestContext.Current.CancellationToken);

    PostgresException error = await Assert.ThrowsAsync<PostgresException>(action);
    Assert.Equal("idx_product_name_super_market_brand", error.ConstraintName);
  }

  [Fact]
  public async Task SaveBatchAsync_RejectsDuplicateAggregateInBatch() {
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", new DateOnly(2026, 7, 28),
      [new ProductFormatObservationParams(1, "l", 1.99m, new Uri("https://example.com/milk.png"))]);
    var product = Product.Create(observation);

    Task action() => _productRepository.SaveBatchAsync([product, product], TestContext.Current.CancellationToken);

    await Assert.ThrowsAsync<ArgumentException>(action);
  }

  [Fact]
  public async Task SaveBatchAsync_PreservesPurchaseSnapshotReference() {
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", new DateOnly(2026, 7, 28),
      [new ProductFormatObservationParams(1, "l", 1.99m, new Uri("https://example.com/milk.png"))]);
    var product = Product.Create(observation);
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);
    Product aggregate = (await _productRepository.GetByIdAsync(product.Id, TestContext.Current.CancellationToken))!;
    Guid initialSnapshotId = await ReadStoredSnapshotIdAsync(product);
    var purchase = new PurchaseDbEntity {
      Id = Guid.CreateVersion7(), PurchasedAt = observation.ObservedOn.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
      Items = [new PurchaseItemDbEntity { Id = Guid.CreateVersion7(), PriceSnapshotId = initialSnapshotId, Amount = 1 }],
    };
    _context.Purchases.Add(purchase);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    aggregate.RegisterObservation(observation with {
      ObservedOn = observation.ObservedOn.AddDays(1),
      Formats = [new ProductFormatObservationParams(1, "l", 2.49m, new Uri("https://example.com/new.png"))],
    });

    await _productRepository.SaveBatchAsync([aggregate], TestContext.Current.CancellationToken);
    Guid actual = await _context.PurchaseItems.Select(value => value.PriceSnapshotId).SingleAsync(TestContext.Current.CancellationToken);

    Assert.Equal(initialSnapshotId, actual);
  }

  [Fact]
  public async Task SaveBatchAsync_PreservesShoppingFormatReference() {
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", new DateOnly(2026, 7, 28),
      [new ProductFormatObservationParams(1, "l", 1.99m, new Uri("https://example.com/milk.png"))]);
    var product = Product.Create(observation);
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);
    Product aggregate = (await _productRepository.GetByIdAsync(product.Id, TestContext.Current.CancellationToken))!;
    Guid formatId = await ReadStoredFormatIdAsync(product);
    _context.ShoppingLists.Add(new ShoppingListDbEntity {
      Icon = "cart",
      Color = "green",
      Id = Guid.CreateVersion7(), Name = "Weekly",
      Items = [new ShoppingItemDbEntity { Id = Guid.CreateVersion7(), ProductFormatId = formatId, Amount = 1 }],
    });
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    aggregate.RegisterObservation(observation with {
      ObservedOn = observation.ObservedOn.AddDays(1),
      Formats = [new ProductFormatObservationParams(1, "l", 2.49m, new Uri("https://example.com/new.png"))],
    });

    await _productRepository.SaveBatchAsync([aggregate], TestContext.Current.CancellationToken);
    Guid actual = await _context.ShoppingItems.Select(value => value.ProductFormatId).SingleAsync(TestContext.Current.CancellationToken);

    Assert.Equal(formatId, actual);
  }

  [Fact]
  public async Task GetBatchAsync_LoadsMatchingProduct() {
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", new DateOnly(2026, 7, 28),
      [new ProductFormatObservationParams(1, "l", 1.99m, new Uri("https://example.com/milk.png"))]);
    var product = Product.Create(observation);
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);
    var identity = new ProductIdentity(MarketId.Create(observation.MarketId), BrandId.Create(observation.BrandId), new ProductName(observation.ProductName));

    IReadOnlyDictionary<ProductIdentity, Product> actual = await _productRepository.GetBatchAsync([identity], TestContext.Current.CancellationToken);

    Assert.Equal(product.Id, actual[identity].Id);
  }

  [Fact]
  public async Task GetBatchAsync_ReturnsNoUnrelatedProducts() {
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", new DateOnly(2026, 7, 28),
      [new ProductFormatObservationParams(1, "l", 1.99m, new Uri("https://example.com/milk.png"))]);
    var product = Product.Create(observation);
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);
    var identity = new ProductIdentity(MarketId.Create(observation.MarketId), BrandId.Create(observation.BrandId), new ProductName(observation.ProductName));
    var other = Product.Create(observation with { ProductName = "Bread" });
    await _productRepository.SaveBatchAsync([other], TestContext.Current.CancellationToken);

    IReadOnlyDictionary<ProductIdentity, Product> actual = await _productRepository.GetBatchAsync([identity], TestContext.Current.CancellationToken);

    Assert.Single(actual);
  }

  [Fact]
  public async Task GetBatchAsync_DoesNotMatchCrossedIdentityComponents() {
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", new DateOnly(2026, 7, 28),
      [new ProductFormatObservationParams(1, "l", 1.99m, new Uri("https://example.com/milk.png"))]);
    var product = Product.Create(observation);
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);
    var otherMarket = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Other market" };
    var otherBrand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Other brand" };
    _context.AddRange(otherMarket, otherBrand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var other = Product.Create(observation with { MarketId = otherMarket.Id, BrandId = otherBrand.Id });
    await _productRepository.SaveBatchAsync([other], TestContext.Current.CancellationToken);
    var firstKey = new ProductIdentity(MarketId.Create(market.Id), BrandId.Create(otherBrand.Id), new ProductName(observation.ProductName));
    var secondKey = new ProductIdentity(MarketId.Create(otherMarket.Id), BrandId.Create(brand.Id), new ProductName(observation.ProductName));

    IReadOnlyDictionary<ProductIdentity, Product> actual = await _productRepository.GetBatchAsync([firstKey, secondKey], TestContext.Current.CancellationToken);

    Assert.Empty(actual);
  }

  [Theory]
  [InlineData("Milk", "MILK")]
  [InlineData("Caf\u00e9", "CAF\u00c9")]
  [InlineData("\u00c1gua", "\u00e1gua")]
  public async Task GetBatchAsync_UsesDomainNameIdentity(string storedName, string requestedName) {
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", new DateOnly(2026, 7, 28),
      [new ProductFormatObservationParams(1, "l", 1.99m, new Uri("https://example.com/milk.png"))]);
    var product = Product.Create(observation with { ProductName = storedName });
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);
    var identity = new ProductIdentity(MarketId.Create(market.Id), BrandId.Create(brand.Id), ProductName.Create(requestedName));

    IReadOnlyDictionary<ProductIdentity, Product> actual = await _productRepository.GetBatchAsync([identity], TestContext.Current.CancellationToken);

    Assert.Equal(product.Id, actual[identity].Id);
  }

  [Fact]
  public async Task GetBatchAsync_PreservesDisplayName() {
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", new DateOnly(2026, 7, 28),
      [new ProductFormatObservationParams(1, "l", 1.99m, new Uri("https://example.com/milk.png"))]);
    var product = Product.Create(observation);
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);
    var identity = new ProductIdentity(MarketId.Create(market.Id), BrandId.Create(brand.Id), ProductName.Create("MILK"));

    IReadOnlyDictionary<ProductIdentity, Product> actual = await _productRepository.GetBatchAsync([identity], TestContext.Current.CancellationToken);

    Assert.True(actual[identity].IsNamed(observation.ProductName));
  }

  [Fact]
  public async Task GetBatchAsync_IgnoresDuplicateIdentityRequests() {
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", new DateOnly(2026, 7, 28),
      [new ProductFormatObservationParams(1, "l", 1.99m, new Uri("https://example.com/milk.png"))]);
    var product = Product.Create(observation);
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);
    var identity = new ProductIdentity(MarketId.Create(observation.MarketId), BrandId.Create(observation.BrandId), new ProductName(observation.ProductName));
    ProductIdentity equivalent = identity with { Name = ProductName.Create("MILK") };

    IReadOnlyDictionary<ProductIdentity, Product> actual = await _productRepository.GetBatchAsync([identity, equivalent], TestContext.Current.CancellationToken);

    Assert.Single(actual);
  }

  [Fact]
  public async Task GetBatchAsync_HydratesAllFormats() {
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", new DateOnly(2026, 7, 28),
      [
        new ProductFormatObservationParams(1, "l", 1.99m, new Uri("https://example.com/milk.png")),
        new ProductFormatObservationParams(2, "l", 3.49m, new Uri("https://example.com/large.png"))
      ]);
    var product = Product.Create(observation);
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);
    var identity = new ProductIdentity(
      MarketId.Create(observation.MarketId),
      BrandId.Create(observation.BrandId),
      new ProductName(observation.ProductName));

    IReadOnlyDictionary<ProductIdentity, Product> actual = await _productRepository.GetBatchAsync([identity], TestContext.Current.CancellationToken);

    Assert.All(observation.Formats, f => actual[identity].OffersFormat(f));
  }

  [Fact]
  public async Task GetBatchAsync_HydratesLatestSnapshot() {
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", new DateOnly(2026, 7, 28),
      [new ProductFormatObservationParams(1, "l", 1.99m, new Uri("https://example.com/milk.png"))]);
    var product = Product.Create(observation);
    for (int day = 1; day <= 30; day++) {
      product.RegisterObservation(observation with {
        ObservedOn = observation.ObservedOn.AddDays(day),
        Formats = [
          new ProductFormatObservationParams(1, "l", 1.99m + day, new Uri("https://example.com/milk.png"))
        ],
      });
    }
    await _productRepository.SaveBatchAsync(
      [product], TestContext.Current.CancellationToken);
    var identity = new ProductIdentity(
      MarketId.Create(observation.MarketId),
      BrandId.Create(observation.BrandId),
      new ProductName(observation.ProductName));

    IReadOnlyDictionary<ProductIdentity, Product> actual = await _productRepository
      .GetBatchAsync([identity], TestContext.Current.CancellationToken);

    ProductFormatObservationParams lastObservation = observation.Formats.Last() with {
      Price = 31.99m
    };
    Assert.True(actual[identity].HasPriceObservation(lastObservation, observation.ObservedOn.AddDays(30)));
  }

  [Fact]
  public async Task GetBatchAsync_HydratesWithoutPendingInserts() {
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", new DateOnly(2026, 7, 28),
      [new ProductFormatObservationParams(1, "l", 1.99m, new Uri("https://example.com/milk.png"))]);
    var product = Product.Create(observation);
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);
    var identity = new ProductIdentity(MarketId.Create(observation.MarketId), BrandId.Create(observation.BrandId), new ProductName(observation.ProductName));

    IReadOnlyDictionary<ProductIdentity, Product> actual = await _productRepository.GetBatchAsync([identity], TestContext.Current.CancellationToken);

    Assert.Equal(0, actual[identity].CountPendingPriceObservations());
  }

  [Fact]
  public async Task GetByIdAsync_HydratesLatestSnapshot() {
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", new DateOnly(2026, 7, 28),
      [new ProductFormatObservationParams(1, "l", 1.99m, new Uri("https://example.com/milk.png"))]);
    var product = Product.Create(observation);
    var lastFormatObservation = new ProductFormatObservationParams(
      1, "l", 2.49m, new Uri("https://example.com/milk.png"));
    product.RegisterObservation(observation with {
      ObservedOn = observation.ObservedOn.AddDays(1),
      Formats = [lastFormatObservation],
    });
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);

    Product? actual = await _productRepository.GetByIdAsync(product.Id, TestContext.Current.CancellationToken);

    Assert.True(actual!.HasPriceObservation(lastFormatObservation, observation.ObservedOn.AddDays(1)));
  }

  [Fact]
  public async Task GetBatchAsync_ReturnsEmptyForMissingIdentity() {
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", new DateOnly(2026, 7, 28),
      [new ProductFormatObservationParams(1, "l", 1.99m, new Uri("https://example.com/milk.png"))]);
    var identity = new ProductIdentity(MarketId.Create(observation.MarketId), BrandId.Create(observation.BrandId), new ProductName(observation.ProductName));

    IReadOnlyDictionary<ProductIdentity, Product> actual = await _productRepository.GetBatchAsync([identity], TestContext.Current.CancellationToken);

    Assert.Empty(actual);
  }

  [Fact]
  public async Task GetBatchAsync_DoesNotQueryForEmptyBatch() {
    var commands = new CommandCounter();
    await using MainContext observed = _fixture.CreateContext(commands);
    var repository = new PostgreSqlProductRepository(observed);

    _ = await repository.GetBatchAsync([], TestContext.Current.CancellationToken);

    Assert.Equal(0, commands.Count);
  }

  [Fact]
  public async Task SaveBatchAsync_DoesNotQueryForEmptyBatch() {
    var commands = new CommandCounter();
    await using MainContext observed = _fixture.CreateContext(commands);
    var repository = new PostgreSqlProductRepository(observed);

    await repository.SaveBatchAsync([], TestContext.Current.CancellationToken);

    Assert.Equal(0, commands.Count);
  }

  [Fact]
  public async Task SaveBatchAsync_PersistsAllRequestedProducts() {
    const int productCount = 1_001;
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", new DateOnly(2026, 7, 28),
      [new ProductFormatObservationParams(1, "l", 1.99m, new Uri("https://example.com/milk.png"))]);
    Product[] products = [.. Enumerable.Range(0, productCount)
      .Select(index => Product.Create(observation with { ProductName = $"Product {index}" }))];

    await _productRepository.SaveBatchAsync(products, TestContext.Current.CancellationToken);
    int count = await _context.PriceSnapshots.CountAsync(TestContext.Current.CancellationToken);

    Assert.Equal(productCount, count);
  }

  [Fact]
  public async Task GetBatchAsync_LoadsAllRequestedProducts() {
    const int productCount = 1_001;
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", new DateOnly(2026, 7, 28),
      [new ProductFormatObservationParams(1, "l", 1.99m, new Uri("https://example.com/milk.png"))]);
    Product[] products = [.. Enumerable.Range(0, productCount)
      .Select(index => Product.Create(observation with { ProductName = $"Product {index}" }))];
    await _productRepository.SaveBatchAsync(products, TestContext.Current.CancellationToken);
    ProductIdentity[] keys = [.. Enumerable.Range(0, productCount).Select(index =>
      new ProductIdentity(MarketId.Create(market.Id), BrandId.Create(brand.Id), new ProductName($"Product {index}")))];
    var commands = new CommandCounter();
    await using MainContext observed = _fixture.CreateContext(commands);
    var repository = new PostgreSqlProductRepository(observed);

    IReadOnlyDictionary<ProductIdentity, Product> actual = await repository.GetBatchAsync(keys, TestContext.Current.CancellationToken);

    Assert.Equal(productCount, actual.Count);
  }

  [Fact]
  public async Task Migration_RejectsCaseInsensitiveProductCollisions() {
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    IMigrator migrator = _context.GetService<IMigrator>();
    var firstId = Guid.CreateVersion7();
    var secondId = Guid.CreateVersion7();
    Exception? failure;
    try {
      await migrator.MigrateAsync("20261025134834_AddCatalogAdminRole", TestContext.Current.CancellationToken);
      _context.Products.AddRange(
        new ProductDbEntity { Id = firstId, Name = "Milk", SuperMarketId = market.Id, BrandId = brand.Id },
        new ProductDbEntity { Id = secondId, Name = "MILK", SuperMarketId = market.Id, BrandId = brand.Id });
      await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
      failure = await Record.ExceptionAsync(() => migrator.MigrateAsync(cancellationToken: TestContext.Current.CancellationToken));
    } finally {
      await _context.Products.ExecuteDeleteAsync(TestContext.Current.CancellationToken);
      await migrator.MigrateAsync(cancellationToken: TestContext.Current.CancellationToken);
    }

    Assert.IsType<PostgresException>(failure);
  }

  [Fact]
  public async Task Migration_PreservesConflictingProductIdentifiers() {
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    IMigrator migrator = _context.GetService<IMigrator>();
    var firstId = Guid.CreateVersion7();
    var secondId = Guid.CreateVersion7();
    Guid[] remaining;
    try {
      await migrator.MigrateAsync("20261025134834_AddCatalogAdminRole", TestContext.Current.CancellationToken);
      _context.Products.AddRange(
        new ProductDbEntity { Id = firstId, Name = "Milk", SuperMarketId = market.Id, BrandId = brand.Id },
        new ProductDbEntity { Id = secondId, Name = "MILK", SuperMarketId = market.Id, BrandId = brand.Id });
      await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
      _ = await Record.ExceptionAsync(() => migrator.MigrateAsync(cancellationToken: TestContext.Current.CancellationToken));
      remaining = await _context.Products.OrderBy(value => value.Id).Select(value => value.Id)
        .ToArrayAsync(TestContext.Current.CancellationToken);
    } finally {
      await _context.Products.ExecuteDeleteAsync(TestContext.Current.CancellationToken);
      await migrator.MigrateAsync(cancellationToken: TestContext.Current.CancellationToken);
    }

    Assert.Equal(new[] { firstId, secondId }.Order(), remaining);
  }

  [Fact]
  public async Task GetBatchAsync_LoadsManyProductsWithoutPerProductQueries() {
    const int productCount = 1_001;
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", new DateOnly(2026, 7, 28),
      [new ProductFormatObservationParams(1, "l", 1.99m, new Uri("https://example.com/milk.png"))]);
    Product[] products = [.. Enumerable.Range(0, productCount)
      .Select(index => Product.Create(observation with { ProductName = $"Product {index}" }))];
    await _productRepository.SaveBatchAsync(products, TestContext.Current.CancellationToken);
    ProductIdentity[] keys = [.. Enumerable.Range(0, productCount).Select(index =>
      new ProductIdentity(MarketId.Create(market.Id), BrandId.Create(brand.Id), new ProductName($"Product {index}")))];
    var commands = new CommandCounter();
    await using MainContext observed = _fixture.CreateContext(commands);
    var repository = new PostgreSqlProductRepository(observed);

    _ = await repository.GetBatchAsync(keys, TestContext.Current.CancellationToken);

    Assert.InRange(commands.Count, 1, 3);
  }

  [Fact]
  public async Task SaveBatchAsync_PreservesPreviouslyCommittedProducts_WhenLaterSaveFails() {
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", new DateOnly(2026, 7, 28),
      [new ProductFormatObservationParams(1, "l", 1.99m, new Uri("https://example.com/milk.png"))]);
    var product = Product.Create(observation);
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);
    var valid = Product.Create(observation with { ProductName = "Yogurt" });
    var invalid = Product.Create(observation with {
      ProductName = "Invalid price",
      Formats = [new ProductFormatObservationParams(1, "l", 0, new Uri("https://example.com/invalid.png"))],
    });

    _ = await Record.ExceptionAsync(() => _productRepository
      .SaveBatchAsync([valid, invalid], TestContext.Current.CancellationToken));

    Guid[] actual = await _context.Products.Select(value => value.Id)
      .ToArrayAsync(TestContext.Current.CancellationToken);
    Assert.Equal([product.Id.Value], actual);
  }

  [Fact]
  public async Task SaveBatchAsync_PreservesPreviouslyCommittedFormats_WhenLaterSaveFails() {
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", new DateOnly(2026, 7, 28),
      [new ProductFormatObservationParams(1, "l", 1.99m, new Uri("https://example.com/milk.png"))]);
    var product = Product.Create(observation);
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);
    Guid[] committedIds = await _context.ProductFormats.AsNoTracking()
      .Select(value => value.Id).ToArrayAsync(TestContext.Current.CancellationToken);
    var valid = Product.Create(observation with { ProductName = "Yogurt" });
    var invalid = Product.Create(observation with {
      ProductName = "Invalid price",
      Formats = [new ProductFormatObservationParams(1, "l", 0, new Uri("https://example.com/invalid.png"))],
    });

    _ = await Record.ExceptionAsync(() => _productRepository
      .SaveBatchAsync([valid, invalid], TestContext.Current.CancellationToken));

    Guid[] actual = await _context.ProductFormats.Select(value => value.Id)
      .ToArrayAsync(TestContext.Current.CancellationToken);
    Assert.Equal(committedIds.Order(), actual.Order());
  }

  [Fact]
  public async Task SaveBatchAsync_PreservesPreviouslyCommittedSnapshots_WhenLaterSaveFails() {
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", new DateOnly(2026, 7, 28),
      [new ProductFormatObservationParams(1, "l", 1.99m, new Uri("https://example.com/milk.png"))]);
    var product = Product.Create(observation);
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);
    Guid[] committedIds = await _context.PriceSnapshots.AsNoTracking()
      .Select(value => value.Id).ToArrayAsync(TestContext.Current.CancellationToken);
    var valid = Product.Create(observation with { ProductName = "Yogurt" });
    var invalid = Product.Create(observation with {
      ProductName = "Invalid price",
      Formats = [new ProductFormatObservationParams(1, "l", 0, new Uri("https://example.com/invalid.png"))],
    });

    _ = await Record.ExceptionAsync(() => _productRepository
      .SaveBatchAsync([valid, invalid], TestContext.Current.CancellationToken));

    Guid[] actual = await _context.PriceSnapshots.Select(value => value.Id)
      .ToArrayAsync(TestContext.Current.CancellationToken);
    Assert.Equal(committedIds.Order(), actual.Order());
  }

  [Fact]
  public async Task SaveBatchAsync_RollsBackAppendedSnapshot_WhenAnotherProductFails() {
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", new DateOnly(2026, 7, 28),
      [new ProductFormatObservationParams(1, "l", 1.99m, new Uri("https://example.com/milk.png"))]);
    var product = Product.Create(observation);
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);
    Guid[] committedIds = await _context.PriceSnapshots.AsNoTracking()
      .Select(value => value.Id).ToArrayAsync(TestContext.Current.CancellationToken);
    Product loaded = (await _productRepository.GetByIdAsync(product.Id, TestContext.Current.CancellationToken))!;
    loaded.RegisterObservation(observation with {
      ObservedOn = observation.ObservedOn.AddDays(1),
      Formats = [new ProductFormatObservationParams(1, "l", 2.49m, new Uri("https://example.com/milk.png"))],
    });
    var invalid = Product.Create(observation with {
      ProductName = "Invalid price",
      Formats = [new ProductFormatObservationParams(1, "l", 0, new Uri("https://example.com/invalid.png"))],
    });

    _ = await Record.ExceptionAsync(() => _productRepository
      .SaveBatchAsync([loaded, invalid], TestContext.Current.CancellationToken));

    Guid[] actual = await _context.PriceSnapshots.Select(value => value.Id)
      .ToArrayAsync(TestContext.Current.CancellationToken);
    Assert.Equal(committedIds.Order(), actual.Order());
  }

  [Fact]
  public async Task SaveBatchAsync_PreservesSnapshotHistory_WhenReloadedBatchesHaveUnchangedObservations() {
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", new DateOnly(2026, 7, 28),
      [new ProductFormatObservationParams(1, "l", 1.99m, new Uri("https://example.com/milk.png"))]);
    const int productCount = 1_001;
    Product[] products = [.. Enumerable.Range(0, productCount)
      .Select(index => Product.Create(observation with { ProductName = $"Product {index}" }))];
    var productNames = new Dictionary<ProductId, string>();
    for (int index = 0; index < products.Length; index++) {
      productNames.Add(products[index].Id, $"Product {index}");
    }
    foreach (Product[] batch in products.Chunk(1000)) {
      await _productRepository.SaveBatchAsync(batch, TestContext.Current.CancellationToken);
    }
    Guid[] expected = await _context.PriceSnapshots.AsNoTracking().OrderBy(snapshot => snapshot.Id)
      .Select(snapshot => snapshot.Id).ToArrayAsync(TestContext.Current.CancellationToken);

    foreach (DateOnly observedOn in new[] { observation.ObservedOn, observation.ObservedOn.AddDays(1) }) {
      foreach (Product[] batch in products.Chunk(1000)) {
        ProductIdentity[] identities = [.. batch.Select(product =>
          new ProductIdentity(MarketId.Create(observation.MarketId), BrandId.Create(observation.BrandId), new ProductName(productNames[product.Id])))];
        IReadOnlyDictionary<ProductIdentity, Product> loaded =
          await _productRepository.GetBatchAsync(identities, TestContext.Current.CancellationToken);
        foreach (Product product in loaded.Values) {
          product.RegisterObservation(observation with { ProductName = productNames[product.Id], ObservedOn = observedOn });
        }
        await _productRepository.SaveBatchAsync([.. loaded.Values], TestContext.Current.CancellationToken);
      }
    }
    Guid[] actual = await _context.PriceSnapshots.OrderBy(snapshot => snapshot.Id)
      .Select(snapshot => snapshot.Id).ToArrayAsync(TestContext.Current.CancellationToken);

    Assert.Equal(expected, actual);
  }

  [Fact]
  public async Task GetProductsAsync_ProjectsLatestPriceAfterMultipleBatchAppends() {
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", new DateOnly(2026, 7, 28),
      [new ProductFormatObservationParams(1, "l", 1.99m, new Uri("https://example.com/milk.png"))]);
    Product[] products = [.. Enumerable.Range(0, 1_001)
      .Select(index => Product.Create(observation with { ProductName = $"Product {index}" }))];
    var productNames = new Dictionary<ProductId, string>();
    for (int index = 0; index < products.Length; index++) {
      productNames.Add(products[index].Id, $"Product {index}");
    }
    foreach (Product product in products) {
      product.RegisterObservation(observation with {
        ProductName = productNames[product.Id],
        ObservedOn = observation.ObservedOn.AddDays(1),
        Formats = [new ProductFormatObservationParams(1, "l", 2.49m, new Uri("https://example.com/milk.png"))],
      });
    }
    foreach (Product[] batch in products.Chunk(1000)) {
      await _productRepository.SaveBatchAsync(batch, TestContext.Current.CancellationToken);
    }
    foreach (Product[] batch in products.Chunk(1000)) {
      ProductIdentity[] identities = [.. batch.Select(product =>
        new ProductIdentity(MarketId.Create(observation.MarketId), BrandId.Create(observation.BrandId), new ProductName(productNames[product.Id])))];
      IReadOnlyDictionary<ProductIdentity, Product> loaded =
        await _productRepository.GetBatchAsync(identities, TestContext.Current.CancellationToken);
      foreach (Product product in loaded.Values) {
        product.RegisterObservation(observation with {
          ProductName = productNames[product.Id],
          ObservedOn = observation.ObservedOn.AddDays(2),
          Formats = [new ProductFormatObservationParams(1, "l", 2.99m, new Uri("https://example.com/milk.png"))],
        });
      }
      await _productRepository.SaveBatchAsync([.. loaded.Values], TestContext.Current.CancellationToken);
    }

    PagedResult<CatalogProduct> actual = await _productRepository.GetProductsAsync(
      new GetMarketProductsFilter("Product 1000", [MarketId.Create(market.Id)], new Pagination(1, 24)),
      TestContext.Current.CancellationToken);

    Assert.Equal(2.99m, actual.Values.Single().Formats.Single().Price);
  }

  [Fact]
  public async Task SaveBatchAsync_RetriesWithFreshAggregatesWithoutDuplicatingCommittedSnapshots() {
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", new DateOnly(2026, 7, 28),
      [new ProductFormatObservationParams(1, "l", 1.99m, new Uri("https://example.com/milk.png"))]);
    var committed = Product.Create(observation);
    await _productRepository.SaveBatchAsync([committed], TestContext.Current.CancellationToken);
    var invalid = Product.Create(observation with {
      ProductName = "Yogurt",
      Formats = [new ProductFormatObservationParams(1, "l", 0, new Uri("https://example.com/yogurt.png"))],
    });
    await Assert.ThrowsAsync<PostgresException>(() =>
      _productRepository.SaveBatchAsync([invalid], TestContext.Current.CancellationToken));
    Product reloaded = (await _productRepository.GetByIdAsync(committed.Id, TestContext.Current.CancellationToken))!;
    reloaded.RegisterObservation(observation);
    var corrected = Product.Create(observation with { ProductName = "Yogurt" });
    Guid committedSnapshotId = await ReadStoredSnapshotIdAsync(committed);

    await _productRepository.SaveBatchAsync([reloaded, corrected], TestContext.Current.CancellationToken);
    var actual = await _context.PriceSnapshots.OrderBy(snapshot => snapshot.ProductFormat.Product.Name)
      .Select(snapshot => new { snapshot.Id, snapshot.ProductFormat.ProductId })
      .ToArrayAsync(TestContext.Current.CancellationToken);

    Assert.Collection(actual,
      first => Assert.Equal(committedSnapshotId, first.Id),
      second => Assert.Equal(corrected.Id.Value, second.ProductId));
  }

  [Fact]
  public async Task SaveBatchAsync_PersistsEveryPendingSnapshotWithItsOwningFormat() {
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", new DateOnly(2026, 7, 28), [
        new ProductFormatObservationParams(1, "l", 1.99m, new Uri("https://example.com/milk.png")),
        new ProductFormatObservationParams(2, "l", 3.49m, new Uri("https://example.com/large.png")),
      ]);
    var product = Product.Create(observation);
    ProductObservationParams second = observation with {
      ObservedOn = observation.ObservedOn.AddDays(1),
      Formats = [
        new ProductFormatObservationParams(1, "l", 2.49m, new Uri("https://example.com/milk.png")),
        new ProductFormatObservationParams(2, "l", 3.99m, new Uri("https://example.com/large.png")),
      ],
    };
    product.RegisterObservation(second);
    ProductObservationParams third = observation with {
      ObservedOn = observation.ObservedOn.AddDays(2),
      Formats = [
        new ProductFormatObservationParams(1, "l", 2.99m, new Uri("https://example.com/milk.png")),
        new ProductFormatObservationParams(2, "l", 4.49m, new Uri("https://example.com/large.png")),
      ],
    };
    product.RegisterObservation(third);
    ProductObservationParams[] observations = [observation, second, third];
    var expected = observations.SelectMany(recorded => recorded.Formats.Select(format => new {
      Quantity = Quantity.Create(format.Quantity, format.UnitOfMeasure).Amount,
      UnitOfMeasure = Quantity.Create(format.Quantity, format.UnitOfMeasure).UnitOfMeasure.Value,
      format.Price,
      recorded.ObservedOn,
    })).OrderBy(value => value.Quantity).ThenBy(value => value.ObservedOn).ToArray();

    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);
    var actual = await _context.PriceSnapshots.OrderBy(snapshot => snapshot.ProductFormat.Quantity)
      .ThenBy(snapshot => snapshot.ObservedOn)
      .Select(snapshot => new {
        snapshot.ProductFormat.Quantity,
        snapshot.ProductFormat.UnitOfMeasure,
        Price = snapshot.PriceAmount,
        snapshot.ObservedOn,
      })
      .ToArrayAsync(TestContext.Current.CancellationToken);

    Assert.Equal(expected, actual);
  }

  [Fact]
  public async Task HistoricalObservation_PersistsRecoveredPriceAtOriginalDate() {
    // Arrange
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var firstDay = new DateOnly(2026, 7, 28);
    var format = new ProductFormatObservationParams(
      1m, "l", 2m, new Uri("https://example.com/milk.png"));
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", firstDay, [format]);
    var product = Product.Create(observation);
    product.RegisterObservation(observation with {
      ObservedOn = firstDay.AddDays(4),
      Formats = [format with { Price = 4m }]
    });
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);
    var identity = ProductIdentity.Create(market.Id, brand.Id, observation.ProductName);
    IReadOnlyDictionary<ProductIdentity, Product> loaded = await _productRepository.GetBatchWithHistoryAsync(
      [identity], firstDay, TestContext.Current.CancellationToken);
    Product aggregate = loaded[identity];

    // Act
    aggregate.RegisterHistoricalObservation(observation with {
      ObservedOn = firstDay.AddDays(2),
      Formats = [format with { Price = 3m }]
    });
    await _productRepository.SaveBatchAsync([aggregate], TestContext.Current.CancellationToken);

    // Assert
    Assert.Equal(3m, await _context.PriceSnapshots
      .Where(value => value.ObservedOn == firstDay.AddDays(2))
      .Select(value => value.PriceAmount)
      .SingleAsync(TestContext.Current.CancellationToken));
  }

  [Fact]
  public async Task HistoricalObservation_PreservesCurrentCataloguePrice() {
    // Arrange
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var firstDay = new DateOnly(2026, 7, 28);
    var format = new ProductFormatObservationParams(
      1m, "l", 2m, new Uri("https://example.com/milk.png"));
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", firstDay, [format]);
    var product = Product.Create(observation);
    product.RegisterObservation(observation with {
      ObservedOn = firstDay.AddDays(4),
      Formats = [format with { Price = 4m }]
    });
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);
    var identity = ProductIdentity.Create(market.Id, brand.Id, observation.ProductName);
    IReadOnlyDictionary<ProductIdentity, Product> loaded = await _productRepository.GetBatchWithHistoryAsync(
      [identity], firstDay, TestContext.Current.CancellationToken);
    Product aggregate = loaded[identity];

    // Act
    aggregate.RegisterHistoricalObservation(observation with {
      ObservedOn = firstDay.AddDays(2),
      Formats = [format with { Price = 3m }]
    });
    await _productRepository.SaveBatchAsync([aggregate], TestContext.Current.CancellationToken);
    Product current = (await _productRepository.GetByIdAsync(product.Id, TestContext.Current.CancellationToken))!;

    // Assert
    Assert.True(current.HasPriceObservation(format with { Price = 4m }, firstDay.AddDays(4)));
  }

  [Fact]
  public async Task HistoricalObservation_PreservesExistingSnapshotIdentifiers() {
    // Arrange
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var firstDay = new DateOnly(2026, 7, 28);
    var format = new ProductFormatObservationParams(
      1m, "l", 2m, new Uri("https://example.com/milk.png"));
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", firstDay, [format]);
    var product = Product.Create(observation);
    product.RegisterObservation(observation with {
      ObservedOn = firstDay.AddDays(4),
      Formats = [format with { Price = 4m }]
    });
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);
    var identity = ProductIdentity.Create(market.Id, brand.Id, observation.ProductName);
    IReadOnlyDictionary<ProductIdentity, Product> loaded = await _productRepository.GetBatchWithHistoryAsync(
      [identity], firstDay, TestContext.Current.CancellationToken);
    Product aggregate = loaded[identity];
    Guid[] expected = await _context.PriceSnapshots.OrderBy(value => value.Id)
      .Select(value => value.Id)
      .ToArrayAsync(TestContext.Current.CancellationToken);

    // Act
    aggregate.RegisterHistoricalObservation(observation with {
      ObservedOn = firstDay.AddDays(2),
      Formats = [format with { Price = 3m }]
    });
    await _productRepository.SaveBatchAsync([aggregate], TestContext.Current.CancellationToken);
    Guid[] actual = await _context.PriceSnapshots.Where(value => value.ObservedOn != firstDay.AddDays(2))
      .OrderBy(value => value.Id)
      .Select(value => value.Id)
      .ToArrayAsync(TestContext.Current.CancellationToken);

    // Assert
    Assert.Equal(expected, actual);
  }

  [Fact]
  public async Task HistoricalObservation_IsRepeatSafeAfterReload() {
    // Arrange
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var firstDay = new DateOnly(2026, 7, 28);
    var format = new ProductFormatObservationParams(
      1m, "l", 2m, new Uri("https://example.com/milk.png"));
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", firstDay, [format]);
    var product = Product.Create(observation);
    product.RegisterObservation(observation with {
      ObservedOn = firstDay.AddDays(4),
      Formats = [format with { Price = 4m }]
    });
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);
    var identity = ProductIdentity.Create(market.Id, brand.Id, observation.ProductName);
    IReadOnlyDictionary<ProductIdentity, Product> loaded = await _productRepository.GetBatchWithHistoryAsync(
      [identity], firstDay, TestContext.Current.CancellationToken);
    Product aggregate = loaded[identity];
    aggregate.RegisterHistoricalObservation(observation with {
      ObservedOn = firstDay.AddDays(2),
      Formats = [format with { Price = 3m }]
    });
    await _productRepository.SaveBatchAsync([aggregate], TestContext.Current.CancellationToken);

    // Act
    IReadOnlyDictionary<ProductIdentity, Product> reloaded = await _productRepository.GetBatchWithHistoryAsync(
      [identity], firstDay, TestContext.Current.CancellationToken);
    reloaded[identity].RegisterHistoricalObservation(observation with {
      ObservedOn = firstDay.AddDays(2),
      Formats = [format with { Price = 3m }]
    });
    await _productRepository.SaveBatchAsync([reloaded[identity]], TestContext.Current.CancellationToken);

    // Assert
    Assert.Equal(3, await _context.PriceSnapshots.CountAsync(TestContext.Current.CancellationToken));
  }

  [Fact]
  public async Task HistoricalObservation_SuppressesPriceMatchingPrecedingSnapshot() {
    // Arrange
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var firstDay = new DateOnly(2026, 7, 28);
    var format = new ProductFormatObservationParams(
      1m, "l", 2m, new Uri("https://example.com/milk.png"));
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", firstDay, [format]);
    var product = Product.Create(observation);
    product.RegisterObservation(observation with {
      ObservedOn = firstDay.AddDays(4),
      Formats = [format with { Price = 4m }]
    });
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);
    var identity = ProductIdentity.Create(market.Id, brand.Id, observation.ProductName);
    IReadOnlyDictionary<ProductIdentity, Product> loaded = await _productRepository.GetBatchWithHistoryAsync(
      [identity], firstDay, TestContext.Current.CancellationToken);
    Product aggregate = loaded[identity];

    // Act
    aggregate.RegisterHistoricalObservation(observation with { ObservedOn = firstDay.AddDays(2) });
    await _productRepository.SaveBatchAsync([aggregate], TestContext.Current.CancellationToken);

    // Assert
    Assert.Equal(2, await _context.PriceSnapshots.CountAsync(TestContext.Current.CancellationToken));
  }

  [Fact]
  public async Task HistoricalObservation_InsertsBeforeEarliestSnapshotEvenWhenPriceMatches() {
    // Arrange
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var firstDay = new DateOnly(2026, 7, 28);
    var format = new ProductFormatObservationParams(
      1m, "l", 2m, new Uri("https://example.com/milk.png"));
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", firstDay, [format]);
    var product = Product.Create(observation);
    product.RegisterObservation(observation with {
      ObservedOn = firstDay.AddDays(4),
      Formats = [format with { Price = 4m }]
    });
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);
    var identity = ProductIdentity.Create(market.Id, brand.Id, observation.ProductName);
    IReadOnlyDictionary<ProductIdentity, Product> loaded = await _productRepository.GetBatchWithHistoryAsync(
      [identity], firstDay.AddDays(-2), TestContext.Current.CancellationToken);
    Product aggregate = loaded[identity];

    // Act
    aggregate.RegisterHistoricalObservation(observation with { ObservedOn = firstDay.AddDays(-2) });
    await _productRepository.SaveBatchAsync([aggregate], TestContext.Current.CancellationToken);

    // Assert
    Assert.Equal(2m, await _context.PriceSnapshots.Where(value => value.ObservedOn == firstDay.AddDays(-2))
      .Select(value => value.PriceAmount)
      .SingleAsync(TestContext.Current.CancellationToken));
  }

  [Fact]
  public async Task GetBatchWithHistoryAsync_RejectsConflictingEarlierPrice() {
    // Arrange
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var firstDay = new DateOnly(2026, 7, 28);
    var format = new ProductFormatObservationParams(
      1m, "l", 2m, new Uri("https://example.com/milk.png"));
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", firstDay, [format]);
    var product = Product.Create(observation);
    product.RegisterObservation(observation with {
      ObservedOn = firstDay.AddDays(4),
      Formats = [format with { Price = 4m }]
    });
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);
    var identity = ProductIdentity.Create(market.Id, brand.Id, observation.ProductName);
    IReadOnlyDictionary<ProductIdentity, Product> loaded = await _productRepository.GetBatchWithHistoryAsync(
      [identity], firstDay, TestContext.Current.CancellationToken);
    Product aggregate = loaded[identity];

    // Act
    void action() => aggregate.RegisterHistoricalObservation(observation with { Formats = [format with { Price = 3m }] });

    // Assert
    Assert.Throws<ConflictingPriceObservationException>(action);
  }

  [Fact]
  public async Task GetBatchAsync_RequiresHistoricalLoadBeforeHistoricalRecording() {
    // Arrange
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var firstDay = new DateOnly(2026, 7, 28);
    var format = new ProductFormatObservationParams(
      1m, "l", 2m, new Uri("https://example.com/milk.png"));
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", firstDay, [format]);
    var product = Product.Create(observation);
    product.RegisterObservation(observation with {
      ObservedOn = firstDay.AddDays(4),
      Formats = [format with { Price = 4m }]
    });
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);
    var identity = ProductIdentity.Create(market.Id, brand.Id, observation.ProductName);
    IReadOnlyDictionary<ProductIdentity, Product> loaded = await _productRepository.GetBatchAsync(
      [identity], TestContext.Current.CancellationToken);

    // Act
    void action() => loaded[identity].RegisterHistoricalObservation(observation with { ObservedOn = firstDay.AddDays(2) });

    // Assert
    Assert.Throws<InsufficientPriceHistoryException>(action);
  }

  [Fact]
  public async Task HistoricalObservation_PreservesLaterSnapshotMadeRedundant() {
    // Arrange
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var firstDay = new DateOnly(2026, 7, 28);
    var format = new ProductFormatObservationParams(
      1m, "l", 2m, new Uri("https://example.com/milk.png"));
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", firstDay, [format]);
    var product = Product.Create(observation);
    product.RegisterObservation(observation with {
      ObservedOn = firstDay.AddDays(4),
      Formats = [format with { Price = 4m }]
    });
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);
    var identity = ProductIdentity.Create(market.Id, brand.Id, observation.ProductName);
    IReadOnlyDictionary<ProductIdentity, Product> loaded = await _productRepository.GetBatchWithHistoryAsync(
      [identity], firstDay, TestContext.Current.CancellationToken);
    Product aggregate = loaded[identity];
    Guid laterId = await _context.PriceSnapshots.Where(value => value.ObservedOn == firstDay.AddDays(4))
      .Select(value => value.Id)
      .SingleAsync(TestContext.Current.CancellationToken);

    // Act
    aggregate.RegisterHistoricalObservation(observation with {
      ObservedOn = firstDay.AddDays(2),
      Formats = [format with { Price = 4m }]
    });
    await _productRepository.SaveBatchAsync([aggregate], TestContext.Current.CancellationToken);

    // Assert
    Assert.Equal(laterId, await _context.PriceSnapshots.Where(value => value.ObservedOn == firstDay.AddDays(4))
      .Select(value => value.Id).SingleAsync(TestContext.Current.CancellationToken));
  }

  [Fact]
  public async Task HistoricalObservation_PreservesFirstFormatImage() {
    // Arrange
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var firstDay = new DateOnly(2026, 7, 28);
    var format = new ProductFormatObservationParams(
      1m, "l", 2m, new Uri("https://example.com/milk.png"));
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", firstDay, [format]);
    var product = Product.Create(observation);
    product.RegisterObservation(observation with {
      ObservedOn = firstDay.AddDays(4),
      Formats = [format with { Price = 4m }]
    });
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);
    var identity = ProductIdentity.Create(market.Id, brand.Id, observation.ProductName);
    IReadOnlyDictionary<ProductIdentity, Product> loaded = await _productRepository.GetBatchWithHistoryAsync(
      [identity], firstDay, TestContext.Current.CancellationToken);
    Product aggregate = loaded[identity];

    // Act
    aggregate.RegisterHistoricalObservation(observation with {
      ObservedOn = firstDay.AddDays(2),
      Formats = [format with { Price = 3m, ImageUrl = new Uri("https://example.com/recovered.png") }]
    });
    await _productRepository.SaveBatchAsync([aggregate], TestContext.Current.CancellationToken);

    // Assert
    Assert.Equal(format.ImageUrl.ToString(), await _context.ProductFormats
      .Select(value => value.ImageUrl)
      .SingleAsync(TestContext.Current.CancellationToken));
  }

  [Theory]
  [InlineData(2)]
  [InlineData(4)]
  public async Task HistoricalObservation_PreservesPurchaseSnapshotReference(decimal confirmedPrice) {
    // Arrange
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var firstDay = new DateOnly(2026, 7, 28);
    var format = new ProductFormatObservationParams(
      1m, "l", 2m, new Uri("https://example.com/milk.png"));
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", firstDay, [format]);
    var product = Product.Create(observation);
    product.RegisterObservation(observation with {
      ObservedOn = firstDay.AddDays(4),
      Formats = [format with { Price = confirmedPrice }]
    });
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);
    var identity = ProductIdentity.Create(market.Id, brand.Id, observation.ProductName);
    IReadOnlyDictionary<ProductIdentity, Product> loaded = await _productRepository.GetBatchWithHistoryAsync(
      [identity], firstDay, TestContext.Current.CancellationToken);
    Product aggregate = loaded[identity];
    Guid initialId = await _context.PriceSnapshots.Where(value => value.ObservedOn == firstDay)
      .Select(value => value.Id).SingleAsync(TestContext.Current.CancellationToken);
    _context.Purchases.Add(new PurchaseDbEntity {
      Id = Guid.CreateVersion7(), PurchasedAt = firstDay.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
      Items = [new PurchaseItemDbEntity { Id = Guid.CreateVersion7(), PriceSnapshotId = initialId, Amount = 1 }]
    });
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);

    // Act
    aggregate.RegisterHistoricalObservation(observation with {
      ObservedOn = firstDay.AddDays(2),
      Formats = [format with { Price = 3m }]
    });
    await _productRepository.SaveBatchAsync([aggregate], TestContext.Current.CancellationToken);

    // Assert
    Assert.Equal(initialId, await _context.PurchaseItems
      .Select(value => value.PriceSnapshotId)
      .SingleAsync(TestContext.Current.CancellationToken));
  }

  [Fact]
  public async Task HistoricalObservation_PreservesShoppingFormatReference() {
    // Arrange
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var firstDay = new DateOnly(2026, 7, 28);
    var format = new ProductFormatObservationParams(
      1m, "l", 2m, new Uri("https://example.com/milk.png"));
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", firstDay, [format]);
    var product = Product.Create(observation);
    product.RegisterObservation(observation with {
      ObservedOn = firstDay.AddDays(4),
      Formats = [format with { Price = 4m }]
    });
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);
    var identity = ProductIdentity.Create(market.Id, brand.Id, observation.ProductName);
    IReadOnlyDictionary<ProductIdentity, Product> loaded = await _productRepository.GetBatchWithHistoryAsync(
      [identity], firstDay, TestContext.Current.CancellationToken);
    Product aggregate = loaded[identity];
    Guid formatId = await ReadStoredFormatIdAsync(product);
    _context.ShoppingLists.Add(new ShoppingListDbEntity {
      Icon = "cart",
      Color = "green",
      Id = Guid.CreateVersion7(), Name = "Weekly",
      Items = [new ShoppingItemDbEntity { Id = Guid.CreateVersion7(), ProductFormatId = formatId, Amount = 1 }]
    });
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);

    // Act
    aggregate.RegisterHistoricalObservation(observation with {
      ObservedOn = firstDay.AddDays(2),
      Formats = [format with { Price = 3m }]
    });
    await _productRepository.SaveBatchAsync([aggregate], TestContext.Current.CancellationToken);

    // Assert
    Assert.Equal(formatId, await _context.ShoppingItems.Select(value => value.ProductFormatId)
      .SingleAsync(TestContext.Current.CancellationToken));
  }

  [Fact]
  public async Task HistoricalObservation_RollsBackRecoveredSnapshotWhenBatchFails() {
    // Arrange
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var firstDay = new DateOnly(2026, 7, 28);
    var format = new ProductFormatObservationParams(
      1m, "l", 2m, new Uri("https://example.com/milk.png"));
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", firstDay, [format]);
    var product = Product.Create(observation);
    product.RegisterObservation(observation with {
      ObservedOn = firstDay.AddDays(4),
      Formats = [format with { Price = 4m }]
    });
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);
    var identity = ProductIdentity.Create(market.Id, brand.Id, observation.ProductName);
    IReadOnlyDictionary<ProductIdentity, Product> loaded = await _productRepository.GetBatchWithHistoryAsync(
      [identity], firstDay, TestContext.Current.CancellationToken);
    Product aggregate = loaded[identity];
    Guid[] expected = await _context.PriceSnapshots.OrderBy(value => value.Id).Select(value => value.Id)
      .ToArrayAsync(TestContext.Current.CancellationToken);
    var invalid = Product.Create(observation with { ProductName = "Bread", Formats = [format with { Price = 0m }] });
    aggregate.RegisterHistoricalObservation(observation with {
      ObservedOn = firstDay.AddDays(2),
      Formats = [format with { Price = 3m }]
    });

    // Act
    _ = await Record.ExceptionAsync(() => _productRepository.SaveBatchAsync(
      [aggregate, invalid], TestContext.Current.CancellationToken));
    Guid[] actual = await _context.PriceSnapshots
      .OrderBy(value => value.Id).Select(value => value.Id)
      .ToArrayAsync(TestContext.Current.CancellationToken);

    // Assert
    Assert.Equal(expected, actual);
  }

  [Theory]
  [InlineData(19, 0, 1, false)]
  [InlineData(19, 14, 2, true)]
  [InlineData(19, 24, 3, true)]
  [InlineData(14, 0, 1, false)]
  [InlineData(14, 14, 2, true)]
  [InlineData(14, 24, 3, true)]
  [InlineData(30, 14, 2, false)]
  [InlineData(30, 24, 3, true)]
  [InlineData(-1, 0, 1, true)]
  [InlineData(-1, 14, 2, true)]
  [InlineData(-1, 24, 3, true)]
  public async Task GetBatchWithHistoryAsync_LoadsAnchorAndLaterSnapshots(
    int requestedOffset, int snapshotOffset, decimal price, bool expected
  ) {
    // Arrange
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var firstDay = new DateOnly(2001, 1, 1);
    var format = new ProductFormatObservationParams(
      1m, "l", 1m, new Uri("https://example.com/milk.png"));
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", firstDay, [format]);
    var product = Product.Create(observation);
    product.RegisterObservation(observation with {
      ObservedOn = firstDay.AddDays(14),
      Formats = [format with { Price = 2m }]
    });
    product.RegisterObservation(observation with {
      ObservedOn = firstDay.AddDays(24),
      Formats = [format with { Price = 3m }]
    });
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);
    var identity = ProductIdentity.Create(market.Id, brand.Id, observation.ProductName);

    // Act
    IReadOnlyDictionary<ProductIdentity, Product> loaded = await _productRepository.GetBatchWithHistoryAsync(
      [identity], firstDay.AddDays(requestedOffset), TestContext.Current.CancellationToken);

    // Assert
    Assert.Equal(expected, loaded[identity].HasPriceObservation(
      format with { Price = price }, firstDay.AddDays(snapshotOffset)));
  }

  [Fact]
  public async Task GetBatchWithHistoryAsync_RejectsHistoricalRecordingBeforeLoadedRange() {
    // Arrange
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var firstDay = new DateOnly(2001, 1, 1);
    var format = new ProductFormatObservationParams(
      1m, "l", 1m, new Uri("https://example.com/milk.png"));
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", firstDay, [format]);
    var product = Product.Create(observation);
    product.RegisterObservation(observation with {
      ObservedOn = firstDay.AddDays(14),
      Formats = [format with { Price = 2m }]
    });
    product.RegisterObservation(observation with {
      ObservedOn = firstDay.AddDays(24),
      Formats = [format with { Price = 3m }]
    });
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);
    var identity = ProductIdentity.Create(market.Id, brand.Id, observation.ProductName);
    IReadOnlyDictionary<ProductIdentity, Product> loaded = await _productRepository.GetBatchWithHistoryAsync(
      [identity], firstDay.AddDays(19), TestContext.Current.CancellationToken);

    // Act
    void action() => loaded[identity].RegisterHistoricalObservation(observation with {
      ObservedOn = firstDay.AddDays(10),
      Formats = [format with { Price = 4m }]
    });

    // Assert
    Assert.Throws<InsufficientPriceHistoryException>(action);
  }

  [Fact]
  public async Task GetBatchWithHistoryAsync_RecordsAgainstAnchorPrice() {
    // Arrange
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var firstDay = new DateOnly(2001, 1, 1);
    var format = new ProductFormatObservationParams(
      1m, "l", 1m, new Uri("https://example.com/milk.png"));
    var observation = new ProductObservationParams(
      market.Id, brand.Id, "Milk", firstDay, [format]);
    var product = Product.Create(observation);
    product.RegisterObservation(observation with {
      ObservedOn = firstDay.AddDays(14),
      Formats = [format with { Price = 2m }]
    });
    product.RegisterObservation(observation with {
      ObservedOn = firstDay.AddDays(24),
      Formats = [format with { Price = 3m }]
    });
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);
    var identity = ProductIdentity.Create(market.Id, brand.Id, observation.ProductName);
    IReadOnlyDictionary<ProductIdentity, Product> loaded = await _productRepository.GetBatchWithHistoryAsync(
      [identity], firstDay.AddDays(19), TestContext.Current.CancellationToken);

    // Act
    loaded[identity].RegisterHistoricalObservation(observation with {
      ObservedOn = firstDay.AddDays(19),
      Formats = [format with { Price = 2m }]
    });
    await _productRepository.SaveBatchAsync([loaded[identity]], TestContext.Current.CancellationToken);

    // Assert
    Assert.Equal(3, await _context.PriceSnapshots.CountAsync(TestContext.Current.CancellationToken));
  }

  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public async Task Repository_RestoresLatestConfirmationAfterUnchangedPrice(bool historicalLoad) {
    // Arrange
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var firstDay = new DateOnly(2026, 7, 28);
    var observation = new ProductObservationParams(market.Id, brand.Id, "Milk", firstDay,
      [new(1m, "l", 2m, new Uri("https://example.com/milk.png"))]);
    var product = Product.Create(observation);
    product.RegisterObservation(observation with { ObservedOn = firstDay.AddDays(2) });
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);
    var identity = ProductIdentity.Create(market.Id, brand.Id, observation.ProductName);
    IReadOnlyDictionary<ProductIdentity, Product> loaded = historicalLoad
      ? await _productRepository.GetBatchWithHistoryAsync([identity], firstDay, TestContext.Current.CancellationToken)
      : await _productRepository.GetBatchAsync([identity], TestContext.Current.CancellationToken);

    // Act
    void action() => loaded[identity].RegisterObservation(observation with { ObservedOn = firstDay.AddDays(1) });

    // Assert
    Assert.Throws<EarlierPriceObservationException>(action);
  }

  [Fact]
  public async Task HistoricalObservation_PersistsRecoveredChangeAndBaselineAtOriginalConfirmationDate() {
    // Arrange
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var firstDay = new DateOnly(2026, 7, 28);
    var format = new ProductFormatObservationParams(1m, "l", 2m, new Uri("https://example.com/milk.png"));
    var observation = new ProductObservationParams(market.Id, brand.Id, "Milk", firstDay, [format]);
    var product = Product.Create(observation);
    product.RegisterObservation(observation with { ObservedOn = firstDay.AddDays(2) });
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);
    var identity = ProductIdentity.Create(market.Id, brand.Id, observation.ProductName);
    IReadOnlyDictionary<ProductIdentity, Product> loaded = await _productRepository.GetBatchWithHistoryAsync(
      [identity], firstDay.AddDays(1), TestContext.Current.CancellationToken);

    // Act
    loaded[identity].RegisterHistoricalObservation(observation with {
      ObservedOn = firstDay.AddDays(1),
      Formats = [format with { Price = 3m }]
    });
    await _productRepository.SaveBatchAsync([loaded[identity]], TestContext.Current.CancellationToken);
    var stored = await _context.PriceSnapshots.OrderBy(snapshot => snapshot.ObservedOn)
      .Select(snapshot => new { snapshot.ObservedOn, snapshot.PriceAmount })
      .ToArrayAsync(TestContext.Current.CancellationToken);

    // Assert
    Assert.Equivalent(new[] {
      new { ObservedOn = firstDay, PriceAmount = 2m },
      new { ObservedOn = firstDay.AddDays(1), PriceAmount = 3m },
      new { ObservedOn = firstDay.AddDays(2), PriceAmount = 2m }
    }, stored, strict: true);
  }

  [Fact]
  public async Task HistoricalObservation_WithBaselinePreservesCurrentCatalogPrice() {
    // Arrange
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var firstDay = new DateOnly(2026, 7, 28);
    var format = new ProductFormatObservationParams(1m, "l", 2m, new Uri("https://example.com/milk.png"));
    var observation = new ProductObservationParams(market.Id, brand.Id, "Milk", firstDay, [format]);
    var product = Product.Create(observation);
    product.RegisterObservation(observation with { ObservedOn = firstDay.AddDays(2) });
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);
    var identity = ProductIdentity.Create(market.Id, brand.Id, observation.ProductName);
    IReadOnlyDictionary<ProductIdentity, Product> loaded = await _productRepository.GetBatchWithHistoryAsync(
      [identity], firstDay.AddDays(1), TestContext.Current.CancellationToken);
    loaded[identity].RegisterHistoricalObservation(observation with {
      ObservedOn = firstDay.AddDays(1),
      Formats = [format with { Price = 3m }]
    });
    await _productRepository.SaveBatchAsync([loaded[identity]], TestContext.Current.CancellationToken);

    // Act
    PagedResult<CatalogProduct> result = await _productRepository.GetProductsAsync(
      new GetMarketProductsFilter(null, [], new Pagination(1, 24)), TestContext.Current.CancellationToken);

    // Assert
    Assert.Equal(format.Price, result.Values.Single().Formats.Single().Price);
  }

  [Fact]
  public async Task HistoricalObservation_WithBaselineRemainsIdempotentAfterRehydration() {
    // Arrange
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var firstDay = new DateOnly(2026, 7, 28);
    var format = new ProductFormatObservationParams(1m, "l", 2m, new Uri("https://example.com/milk.png"));
    var observation = new ProductObservationParams(market.Id, brand.Id, "Milk", firstDay, [format]);
    var product = Product.Create(observation);
    product.RegisterObservation(observation with { ObservedOn = firstDay.AddDays(2) });
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);
    var identity = ProductIdentity.Create(market.Id, brand.Id, observation.ProductName);
    ProductObservationParams recovered = observation with {
      ObservedOn = firstDay.AddDays(1),
      Formats = [format with { Price = 3m }]
    };
    IReadOnlyDictionary<ProductIdentity, Product> loaded = await _productRepository.GetBatchWithHistoryAsync(
      [identity], recovered.ObservedOn, TestContext.Current.CancellationToken);
    loaded[identity].RegisterHistoricalObservation(recovered);
    await _productRepository.SaveBatchAsync([loaded[identity]], TestContext.Current.CancellationToken);
    Guid[] expectedIds = await _context.PriceSnapshots.OrderBy(snapshot => snapshot.Id)
      .Select(snapshot => snapshot.Id).ToArrayAsync(TestContext.Current.CancellationToken);
    loaded = await _productRepository.GetBatchWithHistoryAsync([identity], recovered.ObservedOn, TestContext.Current.CancellationToken);

    // Act
    loaded[identity].RegisterHistoricalObservation(recovered);
    await _productRepository.SaveBatchAsync([loaded[identity]], TestContext.Current.CancellationToken);
    Guid[] storedIds = await _context.PriceSnapshots.OrderBy(snapshot => snapshot.Id)
      .Select(snapshot => snapshot.Id).ToArrayAsync(TestContext.Current.CancellationToken);

    // Assert
    Assert.Equal(expectedIds, storedIds);
  }

  [Fact]
  public async Task SaveBatchAsync_RollsBackConfirmationDateAndBothHistoricalSnapshotsOnFailure() {
    // Arrange
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var firstDay = new DateOnly(2026, 7, 28);
    var format = new ProductFormatObservationParams(1m, "l", 2m, new Uri("https://example.com/milk.png"));
    var observation = new ProductObservationParams(market.Id, brand.Id, "Milk", firstDay, [format]);
    var product = Product.Create(observation);
    product.RegisterObservation(observation with { ObservedOn = firstDay.AddDays(2) });
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);
    Guid originalId = await ReadStoredSnapshotIdAsync(product);
    var identity = ProductIdentity.Create(market.Id, brand.Id, observation.ProductName);
    IReadOnlyDictionary<ProductIdentity, Product> loaded = await _productRepository.GetBatchWithHistoryAsync(
      [identity], firstDay.AddDays(1), TestContext.Current.CancellationToken);
    Product aggregate = loaded[identity];
    aggregate.RegisterHistoricalObservation(observation with {
      ObservedOn = firstDay.AddDays(1),
      Formats = [format with { Price = 3m }]
    });
    aggregate.RegisterObservation(observation with { ObservedOn = firstDay.AddDays(3) });
    var invalid = Product.Create(observation with { ProductName = "Bread", Formats = [format with { Price = 0m }] });

    // Act
    _ = await Record.ExceptionAsync(() => _productRepository.SaveBatchAsync([aggregate, invalid], TestContext.Current.CancellationToken));
    var stored = await _context.PriceSnapshots.Select(snapshot => new {
      snapshot.Id, snapshot.ProductFormat.LastObservedOn
    }).ToArrayAsync(TestContext.Current.CancellationToken);

    // Assert
    Assert.Equivalent(new[] { new { Id = originalId, LastObservedOn = firstDay.AddDays(2) } }, stored, strict: true);
  }

  [Fact]
  public async Task HistoricalObservation_WithBaselinePreservesShoppingListPrice() {
    // Arrange
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    var owner = new UserDbEntity {
      DisplayName = "Shopper",
      Uid = Guid.CreateVersion7(), Username = Guid.CreateVersion7().ToString(),
      EncryptedPassword = "hash", RoleId = UserRoleIds.Shopper
    };
    _context.AddRange(market, brand, owner);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var firstDay = new DateOnly(2026, 7, 28);
    var format = new ProductFormatObservationParams(1m, "l", 2m, new Uri("https://example.com/milk.png"));
    var observation = new ProductObservationParams(market.Id, brand.Id, "Milk", firstDay, [format]);
    var product = Product.Create(observation);
    product.RegisterObservation(observation with { ObservedOn = firstDay.AddDays(2) });
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);
    Guid formatId = await ReadStoredFormatIdAsync(product);
    var list = new ShoppingListDbEntity {
      Icon = "cart",
      Color = "green",
      Id = Guid.CreateVersion7(), Name = "Weekly",
      Ownerships = [new ShoppingListOwnershipDbEntity { UserUid = owner.Uid }],
      Items = [new ShoppingItemDbEntity { Id = Guid.CreateVersion7(), ProductFormatId = formatId, Amount = 1 }]
    };
    _context.ShoppingLists.Add(list);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var identity = ProductIdentity.Create(market.Id, brand.Id, observation.ProductName);
    IReadOnlyDictionary<ProductIdentity, Product> loaded = await _productRepository.GetBatchWithHistoryAsync(
      [identity], firstDay.AddDays(1), TestContext.Current.CancellationToken);
    loaded[identity].RegisterHistoricalObservation(observation with {
      ObservedOn = firstDay.AddDays(1),
      Formats = [format with { Price = 3m }]
    });
    await _productRepository.SaveBatchAsync([loaded[identity]], TestContext.Current.CancellationToken);
    var shopping = new PostgreSqlShoppingListRepository(_context);

    // Act
    GetShoppingList.Response? result = await shopping.GetWithPricesAsync(owner.Uid, list.Id, TestContext.Current.CancellationToken);

    // Assert
    Assert.Equal(format.Price, result!.Items.Single().Format.Price.Amount);
  }

  [Fact]
  public async Task LastObservedOnMigration_BackfillsLatestSnapshotAndPreservesExistingReferences() {
    // Arrange
    var market = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Market" };
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.AddRange(market, brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var firstDay = new DateOnly(2026, 7, 28);
    var format = new ProductFormatObservationParams(1m, "l", 2m, new Uri("https://example.com/milk.png"));
    var observation = new ProductObservationParams(market.Id, brand.Id, "Milk", firstDay, [format]);
    var product = Product.Create(observation);
    product.RegisterObservation(observation with { ObservedOn = firstDay.AddDays(1), Formats = [format with { Price = 3m }] });
    product.RegisterObservation(observation with { ObservedOn = firstDay.AddDays(2) });
    product.RegisterObservation(observation with { ObservedOn = firstDay.AddDays(3) });
    await _productRepository.SaveBatchAsync([product], TestContext.Current.CancellationToken);
    Guid formatId = await ReadStoredFormatIdAsync(product);
    Guid initialId = await _context.PriceSnapshots.Where(snapshot => snapshot.ObservedOn == firstDay)
      .Select(snapshot => snapshot.Id).SingleAsync(TestContext.Current.CancellationToken);
    var purchaseItem = new PurchaseItemDbEntity { Id = Guid.CreateVersion7(), PriceSnapshotId = initialId, Amount = 1 };
    var shoppingItem = new ShoppingItemDbEntity { Id = Guid.CreateVersion7(), ProductFormatId = formatId, Amount = 1 };
    _context.Purchases.Add(new PurchaseDbEntity {
      Id = Guid.CreateVersion7(), PurchasedAt = firstDay.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), Items = [purchaseItem]
    });
    _context.ShoppingLists.Add(new ShoppingListDbEntity { Icon = "cart", Color = "green", Id = Guid.CreateVersion7(), Name = "Weekly", Items = [shoppingItem] });
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var expectedSnapshots = await _context.PriceSnapshots.OrderBy(snapshot => snapshot.Id)
      .Select(snapshot => new { snapshot.Id, snapshot.ObservedOn, snapshot.PriceAmount })
      .ToArrayAsync(TestContext.Current.CancellationToken);
    IMigrator migrator = _context.GetService<IMigrator>();

    // Act
    try {
      await migrator.MigrateAsync("20261206193137_TrackObservationReplayResolution", TestContext.Current.CancellationToken);
      await migrator.MigrateAsync(cancellationToken: TestContext.Current.CancellationToken);
    } finally {
      await migrator.MigrateAsync(cancellationToken: TestContext.Current.CancellationToken);
    }
    var snapshots = await _context.PriceSnapshots.OrderBy(snapshot => snapshot.Id)
      .Select(snapshot => new { snapshot.Id, snapshot.ObservedOn, snapshot.PriceAmount })
      .ToArrayAsync(TestContext.Current.CancellationToken);
    DateOnly lastObservedOn = await _context.ProductFormats.Select(value => value.LastObservedOn)
      .SingleAsync(TestContext.Current.CancellationToken);
    Guid purchaseReference = await _context.PurchaseItems.Where(value => value.Id == purchaseItem.Id)
      .Select(value => value.PriceSnapshotId).SingleAsync(TestContext.Current.CancellationToken);
    Guid shoppingReference = await _context.ShoppingItems.Where(value => value.Id == shoppingItem.Id)
      .Select(value => value.ProductFormatId).SingleAsync(TestContext.Current.CancellationToken);

    // Assert
    Assert.Equivalent(new {
      LastObservedOn = firstDay.AddDays(2), Snapshots = expectedSnapshots,
      PurchaseReference = initialId, ShoppingReference = formatId
    }, new {
      LastObservedOn = lastObservedOn, Snapshots = snapshots,
      PurchaseReference = purchaseReference, ShoppingReference = shoppingReference
    }, strict: true);
  }

  private sealed class CommandCounter : DbCommandInterceptor {
    internal int Count { get; private set; }

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
      DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
      CancellationToken cancellationToken = default
    ) {
      Count++;
      return ValueTask.FromResult(result);
    }

    public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
      DbCommand command, CommandEventData eventData, InterceptionResult<int> result,
      CancellationToken cancellationToken = default
    ) {
      Count++;
      return ValueTask.FromResult(result);
    }
  }

  private async Task<Guid> ReadStoredFormatIdAsync(Product product) {
    return await _context.ProductFormats.AsNoTracking()
      .Where(format => format.ProductId == product.Id.Value)
      .Select(format => format.Id).SingleAsync(TestContext.Current.CancellationToken);
  }

  private async Task<Guid> ReadStoredSnapshotIdAsync(Product product) {
    return await _context.PriceSnapshots.AsNoTracking()
      .Where(snapshot => snapshot.ProductFormat.ProductId == product.Id.Value)
      .Select(snapshot => snapshot.Id).SingleAsync(TestContext.Current.CancellationToken);
  }
}