using System.Text.Json;
using Metaspesa.Application.Abstractions.Markets;
using Metaspesa.Application.Abstractions.Markets.Errors;
using Metaspesa.Application.Markets;
using Metaspesa.Database.Entities;
using Metaspesa.Database.Exceptions;
using Metaspesa.Database.Repositories;
using Metaspesa.Domain.Markets;
using Metaspesa.Domain.SharedKernel.Errors;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NSubstitute;

namespace Metaspesa.Database.IntegrationTests.Markets;

[Collection("Database")]
public sealed class PostgreSqlObservationQuarantineRepositoryTests : IAsyncLifetime {
  private readonly DatabaseFixture _fixture;
  private readonly MainContext _context;
  private readonly MarketDbEntity _market = new() { Id = Guid.CreateVersion7(), Name = "Market" };
  private readonly PostgreSqlObservationQuarantineRepository _repository;
  private readonly JsonSerializerOptions _jsonOptions = new() {
    PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
  };

  public PostgreSqlObservationQuarantineRepositoryTests(DatabaseFixture fixture) {
    _fixture = fixture;
    _context = fixture.CreateContext();
    _repository = new PostgreSqlObservationQuarantineRepository(_context);
  }

  public async ValueTask InitializeAsync() {
    CancellationToken cancellationToken = TestContext.Current.CancellationToken;
    await _context.ObservationQuarantineIncidents.ExecuteDeleteAsync(cancellationToken);
    await _fixture.DeleteShoppingProductReferencesAsync(cancellationToken);
    await _context.PriceSnapshots.ExecuteDeleteAsync(cancellationToken);
    await _context.ProductFormats.ExecuteDeleteAsync(cancellationToken);
    await _context.Products.ExecuteDeleteAsync(cancellationToken);
    await _context.ProductBrands.ExecuteDeleteAsync(cancellationToken);
    await _context.SuperMarkets.ExecuteDeleteAsync(cancellationToken);
    _context.SuperMarkets.Add(_market);
    await _context.SaveChangesAsync(cancellationToken);
  }

  public async ValueTask DisposeAsync() {
    await _context.ObservationQuarantineIncidents.ExecuteDeleteAsync();
    await _context.DisposeAsync();
  }

  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public async Task GetEarliestUnresolvedDateAsync_SelectsEarliestDateAcrossMarkets(
    bool reverseOrder
  ) {
    // Arrange
    var earlierDate = new DateOnly(2026, 7, 28);
    var otherMarket = new MarketDbEntity { Id = Guid.CreateVersion7(), Name = "Other market" };
    _context.SuperMarkets.Add(otherMarket);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var source = new RawProductObservation("Milk", "invalid", "Dairy", "Milk", "image", null);
    var failure = new ProductObservationFailure(_market.Id, source.Category, earlierDate,
      [source], new InvalidObservationPriceException(source.PriceText));
    var earlier = QuarantinedProductObservation.Create(failure with { MarketId = otherMarket.Id });
    var later = QuarantinedProductObservation.Create(failure with { ObservedOn = earlierDate.AddDays(1) });
    await _repository.SaveBatchAsync(reverseOrder ? [later, earlier] : [earlier, later], TestContext.Current.CancellationToken);

    // Act
    DateOnly? result = await _repository.GetEarliestUnresolvedDateAsync(TestContext.Current.CancellationToken);

    // Assert
    Assert.Equal(earlierDate, result);
  }

  [Fact]
  public async Task GetEarliestUnresolvedDateAsync_ExcludesResolvedIncidents() {
    // Arrange
    var earlierDate = new DateOnly(2026, 7, 28);
    var source = new RawProductObservation("Milk", "invalid", "Dairy", "Milk", "image", null);
    var failure = new ProductObservationFailure(_market.Id, source.Category, earlierDate,
      [source], new InvalidObservationPriceException(source.PriceText));
    QuarantinedProductObservation earlier = QuarantinedProductObservation.Create(failure)
      .WithResolution(new DateTimeOffset(2026, 8, 1, 0, 0, 0, TimeSpan.Zero));
    var later = QuarantinedProductObservation.Create(failure with { ObservedOn = earlierDate.AddDays(1) });
    await _repository.SaveBatchAsync([earlier, later], TestContext.Current.CancellationToken);

    // Act
    DateOnly? result = await _repository.GetEarliestUnresolvedDateAsync(TestContext.Current.CancellationToken);

    // Assert
    Assert.Equal(later.ObservedOn, result);
  }

  [Fact]
  public async Task Replay_ResolvedEarlierDateDoesNotBlockLaterUnresolvedDate() {
    // Arrange
    var earlierDate = new DateOnly(2026, 7, 28);
    var source = new RawProductObservation("Milk", "2", "Dairy", "Milk", "https://example.com/milk.png", "1 l");
    var failure = new ProductObservationFailure(_market.Id, source.Category, earlierDate,
      [source], new InvalidObservationPriceException(source.PriceText));
    QuarantinedProductObservation earlier = QuarantinedProductObservation.Create(failure)
      .WithResolution(new DateTimeOffset(2026, 8, 1, 0, 0, 0, TimeSpan.Zero));
    var later = QuarantinedProductObservation.Create(failure with { ObservedOn = earlierDate.AddDays(1) });
    await _repository.SaveBatchAsync([earlier, later], TestContext.Current.CancellationToken);
    IRawProductObservationProcessor processor = Substitute.For<IRawProductObservationProcessor>();
    processor.Process(source).Returns(new ProcessedProductObservation("Milk", "Brand", 2m, 1m, "l", new Uri(source.ImageUrl)));
    IBrandRepository brands = Substitute.For<IBrandRepository>();
    brands.ResolveBrandsAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
      .Returns(new Dictionary<string, Guid> { ["Brand"] = Guid.CreateVersion7() });
    IProductRepository products = Substitute.For<IProductRepository>();
    products.GetBatchWithHistoryAsync(Arg.Any<IReadOnlyCollection<ProductIdentity>>(), later.ObservedOn, Arg.Any<CancellationToken>())
      .Returns(new Dictionary<ProductIdentity, Product>());
    var handler = new ReplayFailedObservations.Handler(_repository, processor, brands, products, TimeProvider.System);

    // Act
    bool resolved = await handler.Handle(new(later.ObservedOn), TestContext.Current.CancellationToken);

    // Assert
    Assert.True(resolved);
  }

  [Fact]
  public async Task GetEarliestUnresolvedDateAsync_PartiallyResolvedDayStillBlocksLaterDays() {
    // Arrange
    var earlierDate = new DateOnly(2026, 7, 28);
    var source = new RawProductObservation("Milk", "invalid", "Dairy", "Milk", "image", null);
    var failure = new ProductObservationFailure(_market.Id, source.Category, earlierDate,
      [source], new InvalidObservationPriceException(source.PriceText));
    var first = QuarantinedProductObservation.Create(failure);
    var remaining = QuarantinedProductObservation.Create(failure);
    var later = QuarantinedProductObservation.Create(failure with { ObservedOn = earlierDate.AddDays(1) });
    await _repository.SaveBatchAsync([first, remaining, later], TestContext.Current.CancellationToken);
    await _repository.SaveBatchAsync([first.WithResolution(new DateTimeOffset(2026, 8, 1, 0, 0, 0, TimeSpan.Zero))],
      TestContext.Current.CancellationToken);
    var handler = new ReplayFailedObservations.Handler(_repository, Substitute.For<IRawProductObservationProcessor>(),
      Substitute.For<IBrandRepository>(), Substitute.For<IProductRepository>(), TimeProvider.System);

    // Act
    Task action() => handler.Handle(new(later.ObservedOn), TestContext.Current.CancellationToken);

    // Assert
    await Assert.ThrowsAsync<EarlierUnresolvedObservationsException>(action);
  }

  [Fact]
  public async Task GetEarliestUnresolvedDateAsync_ReturnsNullWhenAllIncidentsAreResolved() {
    // Arrange
    var source = new RawProductObservation("Milk", "invalid", "Dairy", "Milk", "image", null);
    var failure = new ProductObservationFailure(_market.Id, source.Category, new DateOnly(2026, 7, 28),
      [source], new InvalidObservationPriceException(source.PriceText));
    QuarantinedProductObservation resolved = QuarantinedProductObservation.Create(failure)
      .WithResolution(new DateTimeOffset(2026, 8, 1, 0, 0, 0, TimeSpan.Zero));
    await _repository.SaveBatchAsync([resolved], TestContext.Current.CancellationToken);

    // Act
    DateOnly? result = await _repository.GetEarliestUnresolvedDateAsync(TestContext.Current.CancellationToken);

    // Assert
    Assert.Null(result);
  }

  [Fact]
  public async Task GetEarliestUnresolvedDateAsync_ReturnsNullForEmptyQuarantine() {
    // Act
    DateOnly? result = await _repository.GetEarliestUnresolvedDateAsync(
      TestContext.Current.CancellationToken);

    // Assert
    Assert.Null(result);
  }

  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public async Task SaveBatchAsync_PreservesCompleteOriginalSources(bool grouped) {
    // Arrange
    var source = new RawProductObservation(
      "  Leche €  ", " 1,25 € ", " Lácteos ", " Leche ", " https://example.com/image ", null);
    var failure = new ProductObservationFailure(_market.Id,
      source.Category,
      new DateOnly(2026, 12, 4),
      grouped ? [source, source with { QuantityText = " 2 x 1 L " }, source] : [source],
      new InvalidObservationPriceException(source.PriceText));

    // Act
    await _repository.SaveBatchAsync([QuarantinedProductObservation.Create(failure)], TestContext.Current.CancellationToken);

    // Assert
    string json = await _context.ObservationQuarantineIncidents
      .Select(incident => incident.SourceObservations)
      .SingleAsync(TestContext.Current.CancellationToken);
    RawProductObservation[] restored = JsonSerializer.Deserialize<RawProductObservation[]>(
      json, _jsonOptions)!;
    Assert.Equal(failure.Sources, restored);
  }

  [Fact]
  public async Task SaveBatchAsync_StoresOnlyOriginalRestFieldsAsReplayInput() {
    // Arrange
    var source = new RawProductObservation(
      "Milk", "unknown", "Dairy", "Milk", "image", null);
    var failure = new ProductObservationFailure(_market.Id,
      source.Category,
      new DateOnly(2026, 12, 4),
      [source],
      new InvalidObservationPriceException(source.PriceText));

    // Act
    await _repository.SaveBatchAsync([QuarantinedProductObservation.Create(failure)], TestContext.Current.CancellationToken);

    // Assert
    string json = await _context.ObservationQuarantineIncidents
      .Select(incident => incident.SourceObservations)
      .SingleAsync(TestContext.Current.CancellationToken);
    using var document = JsonDocument.Parse(json);
    string[] fields = [.. document.RootElement[0].EnumerateObject()
      .Select(property => property.Name)
      .Order()
    ];
    string[] expectedFields = [
      "category", "image_url", "name", "price_text", "quantity_text", "subcategory"
    ];
    Assert.Equal(expectedFields, fields);
  }

  [Fact]
  public async Task SaveBatchAsync_PreservesOriginalObservationContext() {
    // Arrange
    var source = new RawProductObservation(
      "Milk", "unknown", "Dairy", "Milk", "image", null);
    var failure = new ProductObservationFailure(
      _market.Id,
      source.Category,
      new DateOnly(2026, 11, 1),
      [source],
      new InvalidObservationPriceException(source.PriceText));

    // Act
    await _repository.SaveBatchAsync([QuarantinedProductObservation.Create(failure)], TestContext.Current.CancellationToken);

    // Assert
    ObservationQuarantineIncidentDbEntity stored = await _context.ObservationQuarantineIncidents
      .SingleAsync(TestContext.Current.CancellationToken);
    Assert.Equal((failure.MarketId, failure.Category, failure.ObservedOn),
      (stored.MarketId, stored.Category, stored.ObservedOn));
  }

  [Fact]
  public async Task SaveBatchAsync_CreatesUnreplayedIncident() {
    // Arrange
    var source = new RawProductObservation(
      "Milk", "unknown", "Dairy", "Milk", "image", null);
    var failure = new ProductObservationFailure(
      _market.Id,
      source.Category,
      new DateOnly(2026, 12, 4),
      [source],
      new InvalidObservationPriceException(source.PriceText));

    // Act
    await _repository.SaveBatchAsync([QuarantinedProductObservation.Create(failure)], TestContext.Current.CancellationToken);

    // Assert
    Assert.Null(await _context.ObservationQuarantineIncidents
      .Select(incident => incident.ReplayTime).SingleAsync(TestContext.Current.CancellationToken));
  }

  [Fact]
  public async Task SaveBatchAsync_StoresClassifiedErrorCode() {
    // Arrange
    var source = new RawProductObservation(
      "Milk", "unknown", "Dairy", "Milk", "image", null);
    var error = new InvalidObservationPriceException(source.PriceText);
    var failure = new ProductObservationFailure(
      _market.Id,
      source.Category,
      new DateOnly(2026, 12, 4),
      [source], error);

    // Act
    await _repository.SaveBatchAsync([QuarantinedProductObservation.Create(failure)], TestContext.Current.CancellationToken);

    // Assert
    string code = await _context.ObservationQuarantineIncidents
      .Select(incident => incident.ErrorCode)
      .SingleAsync(TestContext.Current.CancellationToken);
    Assert.Equal(error.Code, code);
  }

  [Fact]
  public async Task SaveBatchAsync_IdentifiesSharedDomainErrorsByType() {
    // Arrange
    var source = new RawProductObservation(
      "Milk", "1.25", "Dairy", "Milk", "image", "-1 L");
    var error = new InvalidQuantityAmountException(-1m);
    var failure = new ProductObservationFailure(
      _market.Id,
      source.Category,
      new DateOnly(2026, 12, 4),
      [source], error);

    // Act
    await _repository.SaveBatchAsync([QuarantinedProductObservation.Create(failure)], TestContext.Current.CancellationToken);

    // Assert
    string code = await _context.ObservationQuarantineIncidents
      .Select(incident => incident.ErrorCode)
      .SingleAsync(TestContext.Current.CancellationToken);
    Assert.Equal(typeof(InvalidQuantityAmountException).FullName, code);
  }

  [Fact]
  public async Task SaveBatchAsync_PreservesErrorMessage() {
    // Arrange
    var source = new RawProductObservation(
      "Milk", "unknown", "Dairy", "Milk", "image", null);
    var error = new InvalidObservationPriceException(source.PriceText);
    var failure = new ProductObservationFailure(
      _market.Id,
      source.Category,
      new DateOnly(2026, 12, 4),
      [source], error);

    // Act
    await _repository.SaveBatchAsync([QuarantinedProductObservation.Create(failure)], TestContext.Current.CancellationToken);

    // Assert
    string message = await _context.ObservationQuarantineIncidents
      .Select(incident => incident.ErrorMessage)
      .SingleAsync(TestContext.Current.CancellationToken);
    Assert.Equal(error.Message, message);
  }

  [Fact]
  public async Task SaveBatchAsync_PreservesInnerExceptionDiagnostics() {
    // Arrange
    var source = new RawProductObservation(
      "Milk", "unknown", "Dairy", "Milk", "image", null);
    var error = new InvalidObservationPriceException(source.PriceText, new FormatException("Invalid decimal"));
    var failure = new ProductObservationFailure(
      _market.Id,
      source.Category,
      new DateOnly(2026, 12, 4),
      [source], error);

    // Act
    await _repository.SaveBatchAsync([QuarantinedProductObservation.Create(failure)], TestContext.Current.CancellationToken);

    // Assert
    string diagnostics = await _context.ObservationQuarantineIncidents
      .Select(incident => incident.Diagnostics)
      .SingleAsync(TestContext.Current.CancellationToken);
    Assert.Equal(error.ToString(), diagnostics);
  }

  [Fact]
  public async Task SaveBatchAsync_CreatesNewIncidentsForRepeatedFailures() {
    // Arrange
    var source = new RawProductObservation(
      "Milk", "unknown", "Dairy", "Milk", "image", null);
    var failure = new ProductObservationFailure(
      _market.Id,
      source.Category,
      new DateOnly(2026, 12, 4),
      [source],
      new InvalidObservationPriceException(source.PriceText));

    // Act
    await _repository.SaveBatchAsync([QuarantinedProductObservation.Create(failure)], TestContext.Current.CancellationToken);
    await _repository.SaveBatchAsync([QuarantinedProductObservation.Create(failure)], TestContext.Current.CancellationToken);

    // Assert
    Assert.Equal(
      2,
      await _context.ObservationQuarantineIncidents.CountAsync(TestContext.Current.CancellationToken));
  }

  [Fact]
  public async Task SaveBatchAsync_RollsBackWholeBatchWhenOneIncidentIsInvalid() {
    // Arrange
    var source = new RawProductObservation(
      "Milk", "unknown", "Dairy", "Milk", "image", null);
    var failure = new ProductObservationFailure(
      _market.Id,
      source.Category,
      new DateOnly(2026, 12, 4),
      [source],
      new InvalidObservationPriceException(source.PriceText));
    ProductObservationFailure invalid = failure with { Sources = [] };

    // Act
    _ = await Record.ExceptionAsync(() =>
      _repository.SaveBatchAsync([QuarantinedProductObservation.Create(failure), QuarantinedProductObservation.Create(invalid)], TestContext.Current.CancellationToken));

    // Assert
    Assert.Empty(
      await _context.ObservationQuarantineIncidents.ToArrayAsync(TestContext.Current.CancellationToken));
  }

  [Fact]
  public async Task SaveBatchAsync_PreservesEarlierCommittedIncidentsWhenLaterBatchFails() {
    // Arrange
    var source = new RawProductObservation(
      "Milk", "unknown", "Dairy", "Milk", "image", null);
    var failure = new ProductObservationFailure(
      _market.Id,
      source.Category,
      new DateOnly(2026, 12, 4),
      [source],
      new InvalidObservationPriceException(source.PriceText));
    await _repository.SaveBatchAsync([QuarantinedProductObservation.Create(failure)], TestContext.Current.CancellationToken);
    Guid originalId = await _context.ObservationQuarantineIncidents.Select(incident => incident.Id)
      .SingleAsync(TestContext.Current.CancellationToken);

    // Act
    _ = await Record.ExceptionAsync(() => _repository.SaveBatchAsync(
      [QuarantinedProductObservation.Create(failure), QuarantinedProductObservation.Create(failure with { Sources = [] })], TestContext.Current.CancellationToken));

    // Assert
    Assert.Equal(originalId, await _context.ObservationQuarantineIncidents
      .Select(incident => incident.Id)
      .SingleAsync(TestContext.Current.CancellationToken));
  }

  [Fact]
  public async Task SaveBatchAsync_RejectsUnknownMarkets() {
    // Arrange
    var source = new RawProductObservation(
      "Milk", "unknown", "Dairy", "Milk", "image", null);
    var failure = new ProductObservationFailure(
      Guid.CreateVersion7(),
      source.Category,
      new DateOnly(2026, 12, 4),
      [source],
      new InvalidObservationPriceException(source.PriceText));

    // Act
    Task action() =>
      _repository.SaveBatchAsync([QuarantinedProductObservation.Create(failure)], TestContext.Current.CancellationToken);

    // Assert
    await Assert.ThrowsAsync<PostgresException>(action);
  }

  [Fact]
  public async Task SavedIncident_LoadsItsMarketNavigation() {
    // Arrange
    var source = new RawProductObservation(
      "Milk", "unknown", "Dairy", "Milk", "image", null);
    var failure = new ProductObservationFailure(
      _market.Id,
      source.Category,
      new DateOnly(2026, 12, 4),
      [source],
      new InvalidObservationPriceException(source.PriceText));
    await _repository.SaveBatchAsync([QuarantinedProductObservation.Create(failure)], TestContext.Current.CancellationToken);

    // Act
    ObservationQuarantineIncidentDbEntity incident = await _context.ObservationQuarantineIncidents
      .Include(value => value.Market)
      .SingleAsync(TestContext.Current.CancellationToken);

    // Assert
    Assert.Equal(_market.Id, incident.Market.Id);
  }

  [Fact]
  public async Task SavedIncident_PreventsDeletingItsMarket() {
    // Arrange
    var source = new RawProductObservation(
      "Milk", "unknown", "Dairy", "Milk", "image", null);
    var failure = new ProductObservationFailure(
      _market.Id,
      source.Category,
      new DateOnly(2026, 12, 4),
      [source],
      new InvalidObservationPriceException(source.PriceText));
    await _repository.SaveBatchAsync([QuarantinedProductObservation.Create(failure)], TestContext.Current.CancellationToken);

    // Act
    Task action() => _context.SuperMarkets
          .Where(market => market.Id == _market.Id)
          .ExecuteDeleteAsync(TestContext.Current.CancellationToken);

    // Assert
    await Assert.ThrowsAsync<PostgresException>(action);
  }

  [Fact]
  public async Task SaveBatchAsync_PreservesCommittedCatalogueWhenQuarantineFails() {
    // Arrange
    var brand = new BrandDbEntity { Id = Guid.CreateVersion7(), Name = "Brand" };
    _context.ProductBrands.Add(brand);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var observation = new ProductObservationParams(_market.Id, brand.Id, "Milk",
      new DateOnly(2026, 12, 4), [new(1m, "l", 1.25m, new Uri("https://example.com/milk.png"))]);
    var product = Product.Create(observation);
    var products = new PostgreSqlProductRepository(_context);
    await products.SaveBatchAsync([product], TestContext.Current.CancellationToken);
    var failure = new ProductObservationFailure(_market.Id, "Dairy", observation.ObservedOn,
      [], new InvalidObservationPriceException());

    // Act
    _ = await Record.ExceptionAsync(
      () => _repository.SaveBatchAsync([QuarantinedProductObservation.Create(failure)], TestContext.Current.CancellationToken));

    // Assert
    Assert.NotNull(await products.GetByIdAsync(product.Id, TestContext.Current.CancellationToken));
  }

  [Fact]
  public async Task SaveBatchAsync_KeepsIdentityWhenSavingSameIncidentAgain() {
    // Arrange
    var source = new RawProductObservation("Milk", "unknown", "Dairy", "Milk", "image", null);
    var failure = new ProductObservationFailure(_market.Id, source.Category, new DateOnly(2026, 12, 4),
      [source], new InvalidObservationPriceException(source.PriceText));
    var incident = QuarantinedProductObservation.Create(failure);
    await _repository.SaveBatchAsync([incident], TestContext.Current.CancellationToken);

    // Act
    await _repository.SaveBatchAsync([incident], TestContext.Current.CancellationToken);

    // Assert
    Assert.Equal(incident.Id, await _context.ObservationQuarantineIncidents.Select(value => value.Id)
      .SingleAsync(TestContext.Current.CancellationToken));
  }

  [Fact]
  public async Task SaveBatchAsync_PreservesOriginalEvidenceOnUpdate() {
    // Arrange
    var source = new RawProductObservation("Milk", "unknown", "Dairy", "Milk", "image", null);
    var failure = new ProductObservationFailure(_market.Id, source.Category, new DateOnly(2026, 12, 4),
      [source], new InvalidObservationPriceException(source.PriceText));
    var incident = QuarantinedProductObservation.Create(failure);
    await _repository.SaveBatchAsync([incident], TestContext.Current.CancellationToken);
    string original = await _context.ObservationQuarantineIncidents.Select(value => value.SourceObservations)
      .SingleAsync(TestContext.Current.CancellationToken);
    QuarantinedProductObservation updated = incident.WithResolution(new DateTimeOffset(2026, 12, 6, 8, 0, 0, TimeSpan.Zero))
      with { Sources = [source with { Name = "Changed" }] };

    // Act
    await _repository.SaveBatchAsync([updated], TestContext.Current.CancellationToken);

    // Assert
    Assert.Equal(original, await _context.ObservationQuarantineIncidents.Select(value => value.SourceObservations)
      .SingleAsync(TestContext.Current.CancellationToken));
  }

  [Fact]
  public async Task SaveBatchAsync_RollsBackUpdateWhenNewIncidentIsInvalid() {
    // Arrange
    var source = new RawProductObservation("Milk", "unknown", "Dairy", "Milk", "image", null);
    var failure = new ProductObservationFailure(_market.Id, source.Category, new DateOnly(2026, 12, 4),
      [source], new InvalidObservationPriceException(source.PriceText));
    var incident = QuarantinedProductObservation.Create(failure);
    await _repository.SaveBatchAsync([incident], TestContext.Current.CancellationToken);
    QuarantinedProductObservation updated = incident.WithRejection(
      [new InvalidObservationPriceException("new error")], new DateTimeOffset(2026, 12, 6, 8, 0, 0, TimeSpan.Zero));
    var invalid = QuarantinedProductObservation.Create(failure with { Sources = [] });

    // Act
    _ = await Record.ExceptionAsync(() => _repository.SaveBatchAsync([updated, invalid], TestContext.Current.CancellationToken));

    // Assert
    Assert.Null(await _context.ObservationQuarantineIncidents.Select(value => value.ReplayTime)
      .SingleAsync(TestContext.Current.CancellationToken));
  }
}