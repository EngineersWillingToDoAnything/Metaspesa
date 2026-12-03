using Metaspesa.Application.Abstractions.Markets;
using Metaspesa.Application.Markets;
using Metaspesa.Domain.Markets;
using Metaspesa.Domain.Markets.Errors;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Metaspesa.Application.UnitTests.Markets;

public sealed class ScrapeMarketProductsHandlerTests {
  private readonly IMarketScraper _scraper = Substitute.For<IMarketScraper>();
  private readonly IRawProductObservationProcessor _processor = Substitute.For<IRawProductObservationProcessor>();
  private readonly IMarketRepository _markets = Substitute.For<IMarketRepository>();
  private readonly IBrandRepository _brands = Substitute.For<IBrandRepository>();
  private readonly IProductRepository _products = Substitute.For<IProductRepository>();
  private readonly TimeProvider _timeProvider = Substitute.For<TimeProvider>();
  private readonly DateOnly _observedOn = new(2026, 11, 22);
  private readonly Guid _marketId = Guid.CreateVersion7();
  private readonly Guid _brandId = Guid.CreateVersion7();
  private readonly ScrapeMarketProducts.Command _command = new("Alcampo", "38320");
  private readonly RawProductObservation _raw = new("Leche", "1.25", "Lácteos", "Leche", "image", "1 L");
  private readonly ProcessedProductObservation _processed = new(
    "Leche", "Marca", 1.25m, 1m, "l", new Uri("https://example.com/milk.png"));
  private readonly ScrapeMarketProducts.Handler _handler;

  public ScrapeMarketProductsHandlerTests() {
    _timeProvider.GetUtcNow().Returns(
      new DateTimeOffset(2026, 11, 23, 0, 30, 0, TimeSpan.FromHours(2)));
    _markets.ResolveMarketsAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
      .Returns(new Dictionary<string, Guid> { [_command.MarketName] = _marketId });
    _brands.ResolveBrandsAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
      .Returns(new Dictionary<string, Guid> {
        [_processed.BrandName!] = _brandId,
      });
    _products.GetBatchAsync(Arg.Any<IReadOnlyCollection<ProductIdentity>>(), Arg.Any<CancellationToken>())
      .Returns(new Dictionary<ProductIdentity, Product>());
    _scraper.GetCategoriesAsync(_command.MarketName, _command.PostalCode, Arg.Any<CancellationToken>())
      .Returns([_raw.Category]);
    _scraper.GetCategoryProductsAsync(_command.MarketName, _raw.Category, _command.PostalCode, Arg.Any<CancellationToken>())
      .Returns([_raw]);
    _processor.Process(_raw).Returns(_processed);

    _handler = new ScrapeMarketProducts.Handler(
      _scraper, _processor, _markets, _brands, _products, _timeProvider);
  }

  [Fact]
  public async Task Handle_CreatesAndSavesAggregateFromScrapedProducts() {
    // Arrange
    var expectedFormat = new ProductFormatObservationParams(
      _processed.Quantity, _processed.UnitOfMeasure, _processed.Price, _processed.ImageUrl);

    // Act
    await _handler.Handle(_command, TestContext.Current.CancellationToken);

    // Assert
    await _products.Received(1).SaveBatchAsync(
      Arg.Is<IReadOnlyCollection<Product>>(batch => batch.Count == 1 &&
        batch.Single().IsIdentifiedBy(_marketId, _brandId, _processed.Name) &&
        batch.Single().HasPriceObservation(expectedFormat, _observedOn)),
      TestContext.Current.CancellationToken);
  }

  [Fact]
  public async Task Handle_SavesEachCategoryBeforeRequestingTheNext() {
    // Arrange
    string secondCategory = "Básicos";
    _scraper.GetCategoriesAsync(_command.MarketName, _command.PostalCode, Arg.Any<CancellationToken>())
      .Returns([_raw.Category, secondCategory]);
    _scraper.GetCategoryProductsAsync(_command.MarketName, secondCategory, _command.PostalCode, Arg.Any<CancellationToken>())
      .Returns([_raw]);
    CancellationToken cancellationToken = TestContext.Current.CancellationToken;

    // Act
    await _handler.Handle(_command, cancellationToken);

    // Assert
    Received.InOrder(() => {
      _scraper.GetCategoriesAsync(_command.MarketName, _command.PostalCode, cancellationToken);
      _scraper.GetCategoryProductsAsync(_command.MarketName, _raw.Category, _command.PostalCode, cancellationToken);
      _products.SaveBatchAsync(Arg.Any<IReadOnlyCollection<Product>>(), cancellationToken);
      _scraper.GetCategoryProductsAsync(_command.MarketName, secondCategory, _command.PostalCode, cancellationToken);
      _products.SaveBatchAsync(Arg.Any<IReadOnlyCollection<Product>>(), cancellationToken);
    });
  }

  [Fact]
  public async Task Handle_GroupsFormatsOfTheSameProductIntoOneAggregate() {
    // Arrange
    RawProductObservation rawPack = _raw with { QuantityText = "6 x 1 L" };
    ProcessedProductObservation pack = _processed with { Quantity = 6m, Price = 7m };
    _scraper.GetCategoryProductsAsync(_command.MarketName, _raw.Category, _command.PostalCode, Arg.Any<CancellationToken>())
      .Returns([_raw, rawPack]);
    _processor.Process(rawPack).Returns(pack);
    var expectedPack = new ProductFormatObservationParams(
      pack.Quantity, pack.UnitOfMeasure, pack.Price, pack.ImageUrl);

    // Act
    await _handler.Handle(_command, TestContext.Current.CancellationToken);

    // Assert
    await _products.Received(1).SaveBatchAsync(
      Arg.Is<IReadOnlyCollection<Product>>(batch => batch.Count == 1 &&
        batch.Single().CountFormats() == 2 &&
        batch.Single().HasPriceObservation(expectedPack, _observedOn)),
      TestContext.Current.CancellationToken);
  }

  [Fact]
  public async Task Handle_RegistersObservationOnExistingAggregate() {
    // Arrange
    var previousFormat = new ProductFormatObservationParams(
      _processed.Quantity, _processed.UnitOfMeasure, 1m, _processed.ImageUrl);
    var existing = Product.Create(new ProductObservationParams(
      _marketId, _brandId, _processed.Name, _observedOn.AddDays(-1), [previousFormat]));
    var identity = new ProductIdentity(
      MarketId.Create(_marketId), BrandId.Create(_brandId), ProductName.Create(_processed.Name));
    _products.GetBatchAsync(Arg.Any<IReadOnlyCollection<ProductIdentity>>(), Arg.Any<CancellationToken>())
      .Returns(new Dictionary<ProductIdentity, Product> { [identity] = existing });
    ProductFormatObservationParams expected = previousFormat with { Price = _processed.Price };

    // Act
    await _handler.Handle(_command, TestContext.Current.CancellationToken);

    // Assert
    await _products.Received(1).SaveBatchAsync(
      Arg.Is<IReadOnlyCollection<Product>>(batch => batch.Single() == existing &&
        existing.HasPendingPriceObservation(expected, _observedOn)),
      TestContext.Current.CancellationToken);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData(" ")]
  public async Task Handle_RejectsMissingBrandWithoutSavingCategory(
    string? brandName
  ) {
    // Arrange
    RawProductObservation unknown = _raw with { Name = "Unknown" };
    _processor.Process(unknown).Returns(_processed with {
      BrandName = brandName,
    });
    _scraper.GetCategoryProductsAsync(_command.MarketName, _raw.Category,
      _command.PostalCode, Arg.Any<CancellationToken>())
      .Returns([_raw, unknown]);

    // Act / Assert
    await Assert.ThrowsAsync<InvalidBrandNameException>(() =>
      _handler.Handle(_command, TestContext.Current.CancellationToken));
    await _brands.DidNotReceive().ResolveBrandsAsync(
      Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>());
    await _products.DidNotReceive().SaveBatchAsync(
      Arg.Any<IReadOnlyCollection<Product>>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Handle_RejectsRepeatedFormatsBeforeSavingCategory() {
    // Arrange
    _scraper.GetCategoryProductsAsync(_command.MarketName, _raw.Category,
      _command.PostalCode, Arg.Any<CancellationToken>())
      .Returns([_raw, _raw]);

    // Act / Assert
    await Assert.ThrowsAsync<DuplicateObservedProductFormatException>(() =>
      _handler.Handle(_command, TestContext.Current.CancellationToken));
    await _products.DidNotReceive().SaveBatchAsync(
      Arg.Any<IReadOnlyCollection<Product>>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Handle_SkipsEmptyCategories() {
    // Arrange
    _scraper.GetCategoryProductsAsync(_command.MarketName, _raw.Category, _command.PostalCode, Arg.Any<CancellationToken>())
      .Returns([]);

    // Act
    await _handler.Handle(_command, TestContext.Current.CancellationToken);

    // Assert
    await _products.DidNotReceive().SaveBatchAsync(
      Arg.Any<IReadOnlyCollection<Product>>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Handle_DoesNotSaveWhenThereAreNoCategories() {
    // Arrange
    _scraper.GetCategoriesAsync(_command.MarketName, _command.PostalCode, Arg.Any<CancellationToken>()).Returns([]);

    // Act
    await _handler.Handle(_command, TestContext.Current.CancellationToken);

    // Assert
    await _products.DidNotReceive().SaveBatchAsync(
      Arg.Any<IReadOnlyCollection<Product>>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Handle_RejectsUnknownMarketBeforeScraping() {
    // Arrange
    _markets.ResolveMarketsAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
      .Returns(new Dictionary<string, Guid>());

    // Act / Assert
    await Assert.ThrowsAsync<UnknownMarketException>(() =>
      _handler.Handle(_command, TestContext.Current.CancellationToken));
    await _scraper.DidNotReceive().GetCategoriesAsync(
      Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Handle_DoesNotSaveCategoryWithUnknownBrand() {
    // Arrange
    _brands.ResolveBrandsAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
      .Returns(new Dictionary<string, Guid>());

    // Act / Assert
    await Assert.ThrowsAsync<UnknownProductBrandException>(() =>
      _handler.Handle(_command, TestContext.Current.CancellationToken));
    await _products.DidNotReceive().SaveBatchAsync(
      Arg.Any<IReadOnlyCollection<Product>>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Handle_DoesNotSaveCategoryWhenRawProcessingFails() {
    // Arrange
    _processor.Process(_raw).Returns(_ => throw new FormatException("Unrecognized quantity"));

    // Act / Assert
    await Assert.ThrowsAsync<FormatException>(() => _handler.Handle(_command, TestContext.Current.CancellationToken));
    await _products.DidNotReceive().SaveBatchAsync(
      Arg.Any<IReadOnlyCollection<Product>>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Handle_StopsAfterCategoryFetchFailsAndKeepsEarlierBatchSaved() {
    // Arrange
    string failedCategory = "Panadería";
    var failure = new InvalidOperationException("Scraper failed");
    _scraper.GetCategoriesAsync(_command.MarketName, _command.PostalCode, Arg.Any<CancellationToken>())
      .Returns([_raw.Category, failedCategory, "Fruta"]);
    _scraper.GetCategoryProductsAsync(_command.MarketName, failedCategory, _command.PostalCode, Arg.Any<CancellationToken>())
      .ThrowsAsync(failure);

    // Act / Assert
    InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
      _handler.Handle(_command, TestContext.Current.CancellationToken));
    Assert.Same(failure, error);
    await _products.Received(1).SaveBatchAsync(
      Arg.Any<IReadOnlyCollection<Product>>(), TestContext.Current.CancellationToken);
  }

  [Fact]
  public async Task Handle_StopsBeforeNextCategoryWhenSavingFails() {
    // Arrange
    string laterCategory = "Panadería";
    _scraper.GetCategoriesAsync(_command.MarketName, _command.PostalCode, Arg.Any<CancellationToken>())
      .Returns([_raw.Category, laterCategory]);
    _products.SaveBatchAsync(Arg.Any<IReadOnlyCollection<Product>>(), Arg.Any<CancellationToken>())
      .ThrowsAsync(new InvalidOperationException("Save failed"));

    // Act / Assert
    await Assert.ThrowsAsync<InvalidOperationException>(() =>
      _handler.Handle(_command, TestContext.Current.CancellationToken));
    await _scraper.DidNotReceive().GetCategoryProductsAsync(
      _command.MarketName, laterCategory, _command.PostalCode, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Handle_PropagatesCancellationFromNextCategoryAfterSaving() {
    // Arrange
    using var cancellation = new CancellationTokenSource();
    string laterCategory = "Panadería";
    _scraper.GetCategoriesAsync(_command.MarketName, _command.PostalCode, cancellation.Token)
      .Returns([_raw.Category, laterCategory]);
    _products.SaveBatchAsync(Arg.Any<IReadOnlyCollection<Product>>(), cancellation.Token)
      .Returns(async _ => await cancellation.CancelAsync());
    _scraper.GetCategoryProductsAsync(
        _command.MarketName, laterCategory, _command.PostalCode, cancellation.Token)
      .Returns(_ => {
        cancellation.Token.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyCollection<RawProductObservation>>([]);
      });

    // Act / Assert
    await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
      _handler.Handle(_command, cancellation.Token));
    await _products.Received(1).SaveBatchAsync(
      Arg.Any<IReadOnlyCollection<Product>>(), cancellation.Token);
  }

  [Fact]
  public async Task Handle_UsesCurrentUtcDateForEachCategoryBatch() {
    // Arrange
    DateTimeOffset beforeMidnight = new(2026, 11, 22, 23, 59, 0, TimeSpan.Zero);
    DateTimeOffset afterMidnight = beforeMidnight.AddMinutes(2);
    _timeProvider.GetUtcNow().Returns(beforeMidnight, afterMidnight);
    string secondCategory = "Básicos";
    _scraper.GetCategoriesAsync(_command.MarketName, _command.PostalCode, Arg.Any<CancellationToken>())
      .Returns([_raw.Category, secondCategory]);
    _scraper.GetCategoryProductsAsync(_command.MarketName, secondCategory, _command.PostalCode, Arg.Any<CancellationToken>())
      .Returns([_raw]);
    var saved = new List<Product>();
    _products.SaveBatchAsync(Arg.Any<IReadOnlyCollection<Product>>(), Arg.Any<CancellationToken>())
      .Returns(call => {
        saved.Add(call.Arg<IReadOnlyCollection<Product>>().Single());
        return Task.CompletedTask;
      });
    var expectedFormat = new ProductFormatObservationParams(
      _processed.Quantity, _processed.UnitOfMeasure, _processed.Price, _processed.ImageUrl);

    // Act
    await _handler.Handle(_command, TestContext.Current.CancellationToken);

    // Assert
    Assert.Collection(saved,
      product => Assert.True(product.HasPriceObservation(
        expectedFormat, DateOnly.FromDateTime(beforeMidnight.UtcDateTime))),
      product => Assert.True(product.HasPriceObservation(
        expectedFormat, DateOnly.FromDateTime(afterMidnight.UtcDateTime))));
  }
}