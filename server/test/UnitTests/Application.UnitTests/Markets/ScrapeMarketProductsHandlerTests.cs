using Metaspesa.Application.Abstractions.Markets;
using Metaspesa.Application.Abstractions.Markets.Errors;
using Metaspesa.Application.Markets;
using Metaspesa.Domain.Markets;
using Metaspesa.Domain.Markets.Errors;
using Metaspesa.Domain.SharedKernel.Errors;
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
  private readonly IObservationQuarantineRepository _failures = Substitute.For<IObservationQuarantineRepository>();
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
      _scraper, _processor, _markets, _brands, _products, _timeProvider, _failures);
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
  public async Task Handle_SkipsMissingBrandAndSavesValidProducts(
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

    // Act
    await _handler.Handle(_command, TestContext.Current.CancellationToken);

    // Assert
    await _failures.Received(1).SaveBatchAsync(
      Arg.Is<IReadOnlyCollection<QuarantinedProductObservation>>(batch => batch.Count == 1 &&
        batch.Single().Sources.Single() == unknown && batch.Single().ErrorCode == "Market.Brand.Name.Invalid"),
      TestContext.Current.CancellationToken);
    await _products.Received(1).SaveBatchAsync(
      Arg.Is<IReadOnlyCollection<Product>>(batch => batch.Count == 1 &&
        batch.Single().IsNamed(_processed.Name)), TestContext.Current.CancellationToken);
  }

  [Fact]
  public async Task Handle_QuarantinesRepeatedFormatsWithoutSavingProduct() {
    // Arrange
    _scraper.GetCategoryProductsAsync(_command.MarketName, _raw.Category,
      _command.PostalCode, Arg.Any<CancellationToken>())
      .Returns([_raw, _raw]);

    // Act
    await _handler.Handle(_command, TestContext.Current.CancellationToken);

    // Assert
    await _products.DidNotReceive().SaveBatchAsync(
      Arg.Any<IReadOnlyCollection<Product>>(), Arg.Any<CancellationToken>());
    await _failures.Received(1).SaveBatchAsync(
      Arg.Is<IReadOnlyCollection<QuarantinedProductObservation>>(batch => batch.Count == 1 &&
        batch.Single().ErrorCode == "Market.ProductObservation.DuplicateFormat" &&
        batch.Single().Sources.Length == 2 && batch.Single().Sources.All(source => source == _raw)),
      TestContext.Current.CancellationToken);
  }

  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public async Task Handle_RejectsDuplicateGroupAndSavesUnrelatedProduct(bool reverseInput) {
    // Arrange
    RawProductObservation pack = _raw with { QuantityText = "2 L" };
    RawProductObservation bread = _raw with { Name = "Bread" };
    _processor.Process(pack).Returns(_processed with { Quantity = 2m });
    _processor.Process(bread).Returns(_processed with { Name = bread.Name });
    RawProductObservation[] observations = reverseInput
      ? [bread, _raw, pack, _raw]
      : [_raw, pack, _raw, bread];
    _scraper.GetCategoryProductsAsync(_command.MarketName, _raw.Category,
      _command.PostalCode, Arg.Any<CancellationToken>()).Returns(observations);

    // Act
    await _handler.Handle(_command, TestContext.Current.CancellationToken);

    // Assert
    await _products.Received(1).SaveBatchAsync(
      Arg.Is<IReadOnlyCollection<Product>>(batch => batch.Count == 1 && batch.Single().IsNamed(bread.Name)),
      TestContext.Current.CancellationToken);
    await _failures.Received(1).SaveBatchAsync(
      Arg.Is<IReadOnlyCollection<QuarantinedProductObservation>>(batch => batch.Count == 1 &&
        batch.Single().ErrorCode == "Market.ProductObservation.DuplicateFormat" &&
        batch.Single().Sources.Length == 3 && batch.Single().Sources.Contains(pack) &&
        batch.Single().Sources.Count(source => source == _raw) == 2),
      TestContext.Current.CancellationToken);
  }

  [Fact]
  public async Task Handle_QuarantinesCreationFailureAndSavesOtherProducts() {
    // Arrange
    RawProductObservation invalid = _raw with { Name = "Invalid price" };
    _processor.Process(invalid).Returns(_processed with { Name = invalid.Name, Price = -1m });
    _scraper.GetCategoryProductsAsync(_command.MarketName, _raw.Category,
      _command.PostalCode, Arg.Any<CancellationToken>()).Returns([invalid, _raw]);

    // Act
    await _handler.Handle(_command, TestContext.Current.CancellationToken);

    // Assert
    await _products.Received(1).SaveBatchAsync(
      Arg.Is<IReadOnlyCollection<Product>>(batch => batch.Count == 1 && batch.Single().IsNamed(_processed.Name)),
      TestContext.Current.CancellationToken);
    await _failures.Received(1).SaveBatchAsync(
      Arg.Is<IReadOnlyCollection<QuarantinedProductObservation>>(batch => batch.Count == 1 &&
        batch.Single().ErrorCode == "Metaspesa.Domain.SharedKernel.Errors.InvalidMoneyAmountException" && batch.Single().Sources.Single() == invalid),
      TestContext.Current.CancellationToken);
  }

  [Theory]
  [InlineData(0)]
  [InlineData(1)]
  public async Task Handle_ExcludesExistingProductWhenLaterFormatRegistrationFails(int storedDaysLater) {
    // Arrange
    var existingFormat = new ProductFormatObservationParams(
      _processed.Quantity, _processed.UnitOfMeasure, 1m, _processed.ImageUrl);
    var existing = Product.Create(new ProductObservationParams(
      _marketId, _brandId, _processed.Name, _observedOn.AddDays(storedDaysLater), [existingFormat]));
    var identity = ProductIdentity.Create(_marketId, _brandId, _processed.Name);
    _products.GetBatchAsync(Arg.Any<IReadOnlyCollection<ProductIdentity>>(), Arg.Any<CancellationToken>())
      .Returns(new Dictionary<ProductIdentity, Product> { [identity] = existing });
    RawProductObservation pack = _raw with { QuantityText = "2 L" };
    RawProductObservation bread = _raw with { Name = "Bread" };
    _processor.Process(pack).Returns(_processed with { Quantity = 2m });
    _processor.Process(bread).Returns(_processed with { Name = bread.Name });
    _scraper.GetCategoryProductsAsync(_command.MarketName, _raw.Category,
      _command.PostalCode, Arg.Any<CancellationToken>()).Returns([pack, _raw, bread]);

    // Act
    await _handler.Handle(_command, TestContext.Current.CancellationToken);

    // Assert
    await _products.Received(1).SaveBatchAsync(
      Arg.Is<IReadOnlyCollection<Product>>(batch => batch.Count == 1 &&
        batch.Single().IsNamed(bread.Name) && !batch.Contains(existing)),
      TestContext.Current.CancellationToken);
    await _failures.Received(1).SaveBatchAsync(
      Arg.Is<IReadOnlyCollection<QuarantinedProductObservation>>(batch => batch.Count == 1 &&
        batch.Single().Sources.SequenceEqual(new[] { pack, _raw }) &&
        (storedDaysLater == 0
          ? batch.Single().ErrorCode == "Market.ProductObservation.ConflictingPrice"
          : batch.Single().ErrorCode == "Market.ProductObservation.EarlierPrice")),
      TestContext.Current.CancellationToken);
  }

  [Fact]
  public async Task Handle_SubmitsProcessingAndCreationFailuresInSameQuarantineBatch() {
    // Arrange
    RawProductObservation unprocessed = _raw with { Name = "Unparsed" };
    RawProductObservation invalid = _raw with { Name = "Negative price" };
    _processor.Process(unprocessed).Returns(_ => throw new InvalidObservationPriceException());
    _processor.Process(invalid).Returns(_processed with { Name = invalid.Name, Price = -1m });
    _scraper.GetCategoryProductsAsync(_command.MarketName, _raw.Category,
      _command.PostalCode, Arg.Any<CancellationToken>()).Returns([unprocessed, invalid, _raw]);

    // Act
    await _handler.Handle(_command, TestContext.Current.CancellationToken);

    // Assert
    await _failures.Received(1).SaveBatchAsync(
      Arg.Is<IReadOnlyCollection<QuarantinedProductObservation>>(batch => batch.Count == 2 &&
        batch.Any(failure => failure.Sources.Single() == unprocessed && failure.ErrorCode == "Market.Observation.InvalidPrice") &&
        batch.Any(failure => failure.Sources.Single() == invalid && failure.ErrorCode == "Metaspesa.Domain.SharedKernel.Errors.InvalidMoneyAmountException")),
      TestContext.Current.CancellationToken);
  }

  [Fact]
  public async Task Handle_PropagatesProductLookupFailureWithoutQuarantine() {
    // Arrange
    var error = new InvalidOperationException("Product lookup unavailable");
    _products.GetBatchAsync(Arg.Any<IReadOnlyCollection<ProductIdentity>>(), Arg.Any<CancellationToken>())
      .ThrowsAsync(error);

    // Act
    InvalidOperationException result = await Assert.ThrowsAsync<InvalidOperationException>(() =>
      _handler.Handle(_command, TestContext.Current.CancellationToken));

    // Assert
    Assert.Same(error, result);
    await _failures.DidNotReceive().SaveBatchAsync(
      Arg.Any<IReadOnlyCollection<QuarantinedProductObservation>>(), Arg.Any<CancellationToken>());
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
  public async Task Handle_ReportsUnknownBrandWithoutSavingIt() {
    // Arrange
    _brands.ResolveBrandsAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
      .Returns(new Dictionary<string, Guid>());

    // Act
    await _handler.Handle(_command, TestContext.Current.CancellationToken);

    // Assert
    await _failures.Received(1).SaveBatchAsync(
      Arg.Is<IReadOnlyCollection<QuarantinedProductObservation>>(batch => batch.Count == 1 &&
        batch.Single().Sources.Single() == _raw && batch.Single().ErrorCode == "Ingestion.UnknownBrand"),
      TestContext.Current.CancellationToken);
    await _products.DidNotReceive().SaveBatchAsync(
      Arg.Any<IReadOnlyCollection<Product>>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Handle_PropagatesUnexpectedProcessingFailureWithoutReportingIt() {
    // Arrange
    var error = new InvalidOperationException("Processor failed");
    _processor.Process(_raw).Returns(_ => throw error);

    // Act
    InvalidOperationException result = await Assert.ThrowsAsync<InvalidOperationException>(() =>
      _handler.Handle(_command, TestContext.Current.CancellationToken));

    // Assert
    Assert.Same(error, result);
    await _failures.DidNotReceive().SaveBatchAsync(
      Arg.Any<IReadOnlyCollection<QuarantinedProductObservation>>(), Arg.Any<CancellationToken>());
    await _products.DidNotReceive().SaveBatchAsync(
      Arg.Any<IReadOnlyCollection<Product>>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Handle_SavesValidProductsInOneBatchAroundProcessingFailure() {
    // Arrange
    RawProductObservation invalid = _raw with { Name = "Invalid", PriceText = "unknown" };
    RawProductObservation last = _raw with { Name = "Bread" };
    var error = new InvalidObservationPriceException(invalid.PriceText);
    _processor.Process(invalid).Returns(_ => throw error);
    _processor.Process(last).Returns(_processed with { Name = last.Name });
    _scraper.GetCategoryProductsAsync(_command.MarketName, _raw.Category,
      _command.PostalCode, Arg.Any<CancellationToken>()).Returns([_raw, invalid, last]);

    // Act
    await _handler.Handle(_command, TestContext.Current.CancellationToken);

    // Assert
    await _products.Received(1).SaveBatchAsync(
      Arg.Is<IReadOnlyCollection<Product>>(batch => batch.Count == 2 &&
        batch.Any(product => product.IsNamed(_processed.Name)) &&
        batch.Any(product => product.IsNamed(last.Name))), TestContext.Current.CancellationToken);
    await _failures.Received(1).SaveBatchAsync(
      Arg.Is<IReadOnlyCollection<QuarantinedProductObservation>>(batch => batch.Count == 1 &&
        batch.Single().Sources.Single() == invalid && batch.Single().ErrorMessage == error.Message && batch.Single().Diagnostics == error.ToString()),
      TestContext.Current.CancellationToken);
  }

  [Fact]
  public async Task Handle_SavesCollectedFailuresInOneBatchAfterValidProducts() {
    // Arrange
    RawProductObservation invalid = _raw with { Name = "Invalid price", PriceText = "unknown" };
    RawProductObservation unknown = _raw with { Name = "Unknown brand" };
    _processor.Process(invalid).Returns(_ => throw new InvalidObservationPriceException(invalid.PriceText));
    _processor.Process(unknown).Returns(_processed with { Name = unknown.Name, BrandName = "Missing" });
    _scraper.GetCategoryProductsAsync(_command.MarketName, _raw.Category,
      _command.PostalCode, Arg.Any<CancellationToken>()).Returns([_raw, invalid, unknown]);
    CancellationToken cancellationToken = TestContext.Current.CancellationToken;

    // Act
    await _handler.Handle(_command, cancellationToken);

    // Assert
    await _failures.Received(1).SaveBatchAsync(
      Arg.Is<IReadOnlyCollection<QuarantinedProductObservation>>(batch => batch.Count == 2 &&
        batch.Any(failure => failure.Sources.Single() == invalid && failure.ErrorCode == "Market.Observation.InvalidPrice") &&
        batch.Any(failure => failure.Sources.Single() == unknown && failure.ErrorCode == "Ingestion.UnknownBrand")),
      cancellationToken);
    Received.InOrder(() => {
      _products.SaveBatchAsync(Arg.Any<IReadOnlyCollection<Product>>(), cancellationToken);
      _failures.SaveBatchAsync(Arg.Any<IReadOnlyCollection<QuarantinedProductObservation>>(), cancellationToken);
    });
  }

  [Fact]
  public async Task Handle_StopsAfterQuarantineSaveFailsAndKeepsProductsSaved() {
    // Arrange
    RawProductObservation invalid = _raw with { Name = "Invalid" };
    _processor.Process(invalid).Returns(_ => throw new InvalidObservationPriceException());
    _scraper.GetCategoriesAsync(_command.MarketName, _command.PostalCode, Arg.Any<CancellationToken>())
      .Returns([_raw.Category, "Later"]);
    _scraper.GetCategoryProductsAsync(_command.MarketName, _raw.Category,
      _command.PostalCode, Arg.Any<CancellationToken>()).Returns([_raw, invalid]);
    var error = new InvalidOperationException("Quarantine unavailable");
    _failures.SaveBatchAsync(Arg.Any<IReadOnlyCollection<QuarantinedProductObservation>>(), Arg.Any<CancellationToken>())
      .ThrowsAsync(error);

    // Act
    InvalidOperationException result = await Assert.ThrowsAsync<InvalidOperationException>(() =>
      _handler.Handle(_command, TestContext.Current.CancellationToken));

    // Assert
    Assert.Same(error, result);
    await _products.Received(1).SaveBatchAsync(
      Arg.Is<IReadOnlyCollection<Product>>(batch => batch.Count == 1), TestContext.Current.CancellationToken);
    await _scraper.DidNotReceive().GetCategoryProductsAsync(
      _command.MarketName, "Later", _command.PostalCode, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Handle_DoesNotSaveQuarantineWhenProductBatchFails() {
    // Arrange
    RawProductObservation invalid = _raw with { Name = "Invalid" };
    _processor.Process(invalid).Returns(_ => throw new InvalidObservationPriceException());
    _scraper.GetCategoryProductsAsync(_command.MarketName, _raw.Category,
      _command.PostalCode, Arg.Any<CancellationToken>()).Returns([_raw, invalid]);
    _products.SaveBatchAsync(Arg.Any<IReadOnlyCollection<Product>>(), Arg.Any<CancellationToken>())
      .ThrowsAsync(new InvalidOperationException("Catalogue unavailable"));

    // Act / Assert
    await Assert.ThrowsAsync<InvalidOperationException>(() =>
      _handler.Handle(_command, TestContext.Current.CancellationToken));
    await _failures.DidNotReceive().SaveBatchAsync(
      Arg.Any<IReadOnlyCollection<QuarantinedProductObservation>>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Handle_SkipsSharedDomainFailureAndSavesValidProducts() {
    // Arrange
    RawProductObservation invalid = _raw with { Name = "Invalid quantity" };
    var error = new InvalidQuantityAmountException(-1m);
    _processor.Process(invalid).Returns(_ => throw error);
    _scraper.GetCategoryProductsAsync(_command.MarketName, _raw.Category,
      _command.PostalCode, Arg.Any<CancellationToken>()).Returns([invalid, _raw]);

    // Act
    await _handler.Handle(_command, TestContext.Current.CancellationToken);

    // Assert
    await _failures.Received(1).SaveBatchAsync(
      Arg.Is<IReadOnlyCollection<QuarantinedProductObservation>>(batch => batch.Count == 1 &&
        batch.Single().Sources.Single() == invalid && batch.Single().ErrorMessage == error.Message && batch.Single().Diagnostics == error.ToString()),
      TestContext.Current.CancellationToken);
    await _products.Received(1).SaveBatchAsync(
      Arg.Is<IReadOnlyCollection<Product>>(batch => batch.Count == 1 &&
        batch.Single().IsNamed(_processed.Name)), TestContext.Current.CancellationToken);
  }

  [Fact]
  public async Task Handle_RetainsOriginalFailedFieldsWithoutNormalization() {
    // Arrange
    var invalid = new RawProductObservation(
      "  Leche €  ", "  unknown € ", " Lácteos ", " Leche ", " /image ", null);
    var error = new InvalidObservationPriceException();
    _processor.Process(invalid).Returns(_ => throw error);
    _scraper.GetCategoryProductsAsync(_command.MarketName, _raw.Category,
      _command.PostalCode, Arg.Any<CancellationToken>()).Returns([invalid]);

    // Act
    await _handler.Handle(_command, TestContext.Current.CancellationToken);

    // Assert
    await _failures.Received(1).SaveBatchAsync(
      Arg.Is<IReadOnlyCollection<QuarantinedProductObservation>>(batch => batch.Count == 1 &&
        ReferenceEquals(batch.Single().Sources.Single(), invalid) && batch.Single().ErrorMessage == error.Message && batch.Single().Diagnostics == error.ToString() &&
        batch.Single().MarketId == _marketId && batch.Single().Category == _raw.Category &&
        batch.Single().ObservedOn == _observedOn), TestContext.Current.CancellationToken);
  }

  [Fact]
  public async Task Handle_SkipsUnknownBrandAndSavesOtherProducts() {
    // Arrange
    RawProductObservation unknown = _raw with { Name = "Unknown" };
    _processor.Process(unknown).Returns(_processed with { Name = unknown.Name, BrandName = "Missing" });
    _scraper.GetCategoryProductsAsync(_command.MarketName, _raw.Category,
      _command.PostalCode, Arg.Any<CancellationToken>()).Returns([unknown, _raw]);

    // Act
    await _handler.Handle(_command, TestContext.Current.CancellationToken);

    // Assert
    await _products.Received(1).SaveBatchAsync(
      Arg.Is<IReadOnlyCollection<Product>>(batch => batch.Count == 1 &&
        batch.Single().IsNamed(_processed.Name)), TestContext.Current.CancellationToken);
  }

  [Fact]
  public async Task Handle_SkipsInvalidProductNameAndSavesOtherProducts() {
    // Arrange
    RawProductObservation invalid = _raw with { Name = "Invalid" };
    _processor.Process(invalid).Returns(_processed with { Name = " " });
    _scraper.GetCategoryProductsAsync(_command.MarketName, _raw.Category,
      _command.PostalCode, Arg.Any<CancellationToken>()).Returns([invalid, _raw]);

    // Act
    await _handler.Handle(_command, TestContext.Current.CancellationToken);

    // Assert
    await _failures.Received(1).SaveBatchAsync(
      Arg.Is<IReadOnlyCollection<QuarantinedProductObservation>>(batch => batch.Count == 1 &&
        batch.Single().Sources.Single() == invalid && batch.Single().ErrorCode == "Market.Product.Name.Invalid"),
      TestContext.Current.CancellationToken);
    await _products.Received(1).SaveBatchAsync(
      Arg.Is<IReadOnlyCollection<Product>>(batch => batch.Count == 1), TestContext.Current.CancellationToken);
  }

  [Fact]
  public async Task Handle_PropagatesProcessorCancellationWithoutReportingProductFailure() {
    // Arrange
    var error = new OperationCanceledException();
    _processor.Process(_raw).Returns(_ => throw error);

    // Act
    OperationCanceledException result = await Assert.ThrowsAsync<OperationCanceledException>(() =>
      _handler.Handle(_command, TestContext.Current.CancellationToken));

    // Assert
    Assert.Same(error, result);
    await _failures.DidNotReceive().SaveBatchAsync(
      Arg.Any<IReadOnlyCollection<QuarantinedProductObservation>>(), Arg.Any<CancellationToken>());
    await _products.DidNotReceive().SaveBatchAsync(
      Arg.Any<IReadOnlyCollection<Product>>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Handle_PropagatesBrandRepositoryFailureWithoutReportingProductFailure() {
    // Arrange
    var error = new InvalidOperationException("Database unavailable");
    _brands.ResolveBrandsAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
      .ThrowsAsync(error);

    // Act
    InvalidOperationException result = await Assert.ThrowsAsync<InvalidOperationException>(() =>
      _handler.Handle(_command, TestContext.Current.CancellationToken));

    // Assert
    Assert.Same(error, result);
    await _failures.DidNotReceive().SaveBatchAsync(
      Arg.Any<IReadOnlyCollection<QuarantinedProductObservation>>(), Arg.Any<CancellationToken>());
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