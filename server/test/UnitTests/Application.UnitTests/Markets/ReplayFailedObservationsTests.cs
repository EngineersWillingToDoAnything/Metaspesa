using System.Collections.Immutable;
using Metaspesa.Application.Abstractions.Markets;
using Metaspesa.Application.Abstractions.Markets.Errors;
using Metaspesa.Application.Markets;
using Metaspesa.Domain.Markets;
using Metaspesa.Domain.Markets.Errors;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Metaspesa.Application.UnitTests.Markets;

public sealed class ReplayFailedObservationsTests {
  private readonly IObservationQuarantineRepository _incidents = Substitute.For<IObservationQuarantineRepository>();
  private readonly IRawProductObservationProcessor _processor = Substitute.For<IRawProductObservationProcessor>();
  private readonly IBrandRepository _brands = Substitute.For<IBrandRepository>();
  private readonly IProductRepository _products = Substitute.For<IProductRepository>();
  private readonly TimeProvider _clock = Substitute.For<TimeProvider>();
  private readonly DateOnly _observedOn = new(2026, 12, 4);
  private readonly DateTimeOffset _replayTime = new(2026, 12, 6, 8, 0, 0, TimeSpan.Zero);
  private readonly Guid _marketId = Guid.CreateVersion7();
  private readonly Guid _brandId = Guid.CreateVersion7();
  private readonly RawProductObservation _source = new("  Milk €  ", " 1,25 € ", "Dairy", "Milk", "image", null);
  private readonly ProcessedProductObservation _processed = new("Milk", "Brand", 1.25m, 1m, "l", new Uri("https://example.com/milk.png"));
  private readonly QuarantinedProductObservation _incident;
  private readonly ReplayFailedObservations.Handler _handler;

  public ReplayFailedObservationsTests() {
    _incident = new QuarantinedProductObservation(
      Guid.CreateVersion7(),
      _marketId,
      _source.Category,
      _observedOn,
      [_source],
      "original",
      "original",
      "original");
    _incidents.GetUnresolvedAsync(_observedOn, Arg.Any<CancellationToken>())
      .Returns([_incident]);
    _incidents.GetEarliestUnresolvedDateAsync(Arg.Any<CancellationToken>())
      .Returns(_observedOn);
    _processor.Process(_source).Returns(_processed);
    _clock.GetUtcNow().Returns(_replayTime);
    _brands.ResolveBrandsAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
      .Returns(new Dictionary<string, Guid> { ["Brand"] = _brandId });
    _products.GetBatchWithHistoryAsync(Arg.Any<IReadOnlyCollection<ProductIdentity>>(), Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
      .Returns(new Dictionary<ProductIdentity, Product>());

    _handler = new ReplayFailedObservations.Handler(
      _incidents, _processor, _brands, _products, _clock);
  }

  [Fact]
  public async Task Handle_RejectsLaterDateWhileEarlierIncidentsRemainUnresolved() {
    // Arrange
    _incidents.GetEarliestUnresolvedDateAsync(Arg.Any<CancellationToken>())
      .Returns(_observedOn.AddDays(-1));

    // Act
    Task action() => _handler.Handle(
      new(_observedOn), TestContext.Current.CancellationToken);

    // Assert
    await Assert.ThrowsAsync<EarlierUnresolvedObservationsException>(action);
  }

  [Fact]
  public async Task Handle_EmptyDateFailsWhenEarlierIncidentsRemainUnresolved() {
    // Arrange
    _incidents.GetUnresolvedAsync(_observedOn, Arg.Any<CancellationToken>())
      .Returns([]);
    _incidents.GetEarliestUnresolvedDateAsync(Arg.Any<CancellationToken>())
      .Returns(_observedOn.AddDays(-1));

    // Act
    Task action() => _handler.Handle(
      new(_observedOn), TestContext.Current.CancellationToken);

    // Assert
    await Assert.ThrowsAsync<EarlierUnresolvedObservationsException>(action);
  }

  [Fact]
  public async Task Handle_ResolvesSuccessfulIncidentAtReplayTime() {
    // Act
    await _handler.Handle(new(_observedOn), TestContext.Current.CancellationToken);

    // Assert
    await _incidents.Received(1).SaveBatchAsync(
      Arg.Is<IReadOnlyCollection<QuarantinedProductObservation>>(results =>
          results.Single().Id == _incident.Id &&
          results.Single().IsResolved &&
          results.Single().ReplayTime == _replayTime),
        TestContext.Current.CancellationToken);
  }

  [Fact]
  public async Task Handle_PreservesOriginalObservationDateInAcceptedProduct() {
    // Arrange
    var expected = new ProductFormatObservationParams(
      1m, "l", _processed.Price, _processed.ImageUrl);

    // Act
    await _handler.Handle(new(_observedOn), TestContext.Current.CancellationToken);

    // Assert
    await _products.Received(1).SaveBatchAsync(
      Arg.Is<IReadOnlyCollection<Product>>(products =>
        products.Single().HasPriceObservation(expected, _observedOn)),
      TestContext.Current.CancellationToken);
  }

  [Fact]
  public async Task Handle_ReprocessesUntouchedOriginalSource() {
    // Act
    await _handler.Handle(new(_observedOn), TestContext.Current.CancellationToken);

    // Assert
    _processor.Received(1).Process(_source);
  }

  [Fact]
  public async Task Handle_UpdatesSameIncidentWhenErrorChanges() {
    // Arrange
    _processor.Process(_source).Throws<InvalidObservationPriceException>();

    // Act
    await _handler.Handle(new(_observedOn), TestContext.Current.CancellationToken);

    // Assert
    await _incidents.Received(1).SaveBatchAsync(
      Arg.Is<IReadOnlyCollection<QuarantinedProductObservation>>(results =>
        results.Single().Id == _incident.Id &&
        results.Single().ErrorCode == "Market.Observation.InvalidPrice" &&
        !results.Single().IsResolved),
      TestContext.Current.CancellationToken);
  }

  [Fact]
  public async Task Handle_PreservesIncidentIdentityOnRejection() {
    // Arrange
    _processor.Process(_source).Throws<InvalidObservationPriceException>();

    // Act
    await _handler.Handle(new(_observedOn), TestContext.Current.CancellationToken);

    // Assert
    await _incidents.Received(1).SaveBatchAsync(
      Arg.Is<IReadOnlyCollection<QuarantinedProductObservation>>(incidents =>
        incidents.Single().Id == _incident.Id),
      TestContext.Current.CancellationToken);
  }

  [Fact]
  public async Task Handle_LeavesWholeIncidentUnresolvedWhenOneSourceFails() {
    // Arrange
    RawProductObservation invalid = _source with { Name = "Invalid" };
    _incidents.GetUnresolvedAsync(_observedOn, Arg.Any<CancellationToken>())
      .Returns([_incident with { Sources = [_source, invalid] }]);
    _processor.Process(invalid).Throws<InvalidObservationPriceException>();

    // Act
    await _handler.Handle(new(_observedOn), TestContext.Current.CancellationToken);

    // Assert
    await _incidents.Received(1).SaveBatchAsync(
      Arg.Is<IReadOnlyCollection<QuarantinedProductObservation>>(results =>
        !results.Single().IsResolved),
      TestContext.Current.CancellationToken);
  }

  [Fact]
  public async Task Handle_RejectsIdenticalDuplicateFormats() {
    // Arrange
    _incidents.GetUnresolvedAsync(_observedOn, Arg.Any<CancellationToken>())
      .Returns([_incident with { Sources = [_source, _source] }]);

    // Act
    await _handler.Handle(new(_observedOn), TestContext.Current.CancellationToken);

    // Assert
    await _incidents.Received(1).SaveBatchAsync(
      Arg.Is<IReadOnlyCollection<QuarantinedProductObservation>>(results =>
        results.Single().ErrorCode == "Market.ProductObservation.DuplicateFormat"),
      TestContext.Current.CancellationToken);
  }

  [Fact]
  public async Task Handle_RegroupsSourcesAfterProcessorFix() {
    // Arrange
    RawProductObservation bread = _source with { Name = "Bread" };
    _processor.Process(bread).Returns(_processed with { Name = "Bread" });
    _incidents.GetUnresolvedAsync(_observedOn, Arg.Any<CancellationToken>())
      .Returns([_incident with { Sources = [_source, bread] }]);

    // Act
    await _handler.Handle(new(_observedOn), TestContext.Current.CancellationToken);

    // Assert
    await _products.Received(1).SaveBatchAsync(
      Arg.Is<IReadOnlyCollection<Product>>(products => products.Count == 2),
      TestContext.Current.CancellationToken);
  }

  [Fact]
  public async Task Handle_QuarantinesUnknownBrandAsReplayRejection() {
    // Arrange
    _brands.ResolveBrandsAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>()).Returns(new Dictionary<string, Guid>());

    // Act
    await _handler.Handle(new(_observedOn), TestContext.Current.CancellationToken);

    // Assert
    await _incidents.Received(1).SaveBatchAsync(
      Arg.Is<IReadOnlyCollection<QuarantinedProductObservation>>(results =>
        results.Single().ErrorCode == "Ingestion.UnknownBrand"),
      TestContext.Current.CancellationToken);
  }

  [Fact]
  public async Task Handle_UsesHistoricalOperationForExistingProducts() {
    // Arrange
    var identity = ProductIdentity.Create(_marketId, _brandId, _processed.Name);
    var format = new ProductFormatObservationParams(1m, "l", 2m, _processed.ImageUrl);
    var product = Product.Create(new ProductObservationParams(_marketId, _brandId, _processed.Name, _observedOn.AddDays(2), [format]));
    _products.GetBatchWithHistoryAsync(Arg.Any<IReadOnlyCollection<ProductIdentity>>(), _observedOn, Arg.Any<CancellationToken>())
      .Returns(new Dictionary<ProductIdentity, Product> { [identity] = product });

    // Act
    await _handler.Handle(new(_observedOn), TestContext.Current.CancellationToken);

    // Assert
    Assert.True(product.HasPendingPriceObservation(format with { Price = _processed.Price }, _observedOn));
  }

  [Fact]
  public async Task Handle_DoesNotWriteWhenNoIncidentsMatch() {
    // Arrange
    _incidents.GetUnresolvedAsync(_observedOn, Arg.Any<CancellationToken>())
      .Returns([]);

    // Act
    await _handler.Handle(new(_observedOn), TestContext.Current.CancellationToken);

    // Assert
    await _incidents.DidNotReceive()
      .SaveBatchAsync(Arg.Any<IReadOnlyCollection<QuarantinedProductObservation>>(),
      Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Handle_RejectsMissingObservationDate() {
    // Act
    Task action() => _handler.Handle(new(default), TestContext.Current.CancellationToken);

    // Assert
    await Assert.ThrowsAsync<InvalidPriceSnapshotObservedOnException>(action);
  }

  [Fact]
  public async Task Handle_SavesIncidentOutcomesAfterPartialSuccess() {
    // Arrange
    RawProductObservation invalid = _source with { Name = "Invalid" };
    _processor.Process(invalid).Throws<InvalidObservationPriceException>();
    _incidents.GetUnresolvedAsync(_observedOn, Arg.Any<CancellationToken>()).Returns([
      _incident, _incident with { Id = Guid.CreateVersion7(), Sources = [invalid] }]);

    // Act
    await _handler.Handle(new(_observedOn), TestContext.Current.CancellationToken);

    // Assert
    await _incidents.Received(1).SaveBatchAsync(
      Arg.Is<IReadOnlyCollection<QuarantinedProductObservation>>(incidents =>
        incidents.Count == 2 &&
        incidents.Count(incident => incident.IsResolved) == 1),
      TestContext.Current.CancellationToken);
  }

  [Fact]
  public async Task Handle_ReturnsTrueWhenAllIncidentsResolve() {
    // Act
    bool resolved = await _handler.Handle(
      new(_observedOn), TestContext.Current.CancellationToken);

    // Assert
    Assert.True(resolved);
  }

  [Fact]
  public async Task Handle_ReturnsTrueWhenNoIncidentsMatch() {
    // Arrange
    _incidents.GetUnresolvedAsync(_observedOn, Arg.Any<CancellationToken>())
      .Returns([]);

    // Act
    bool resolved = await _handler.Handle(
      new(_observedOn), TestContext.Current.CancellationToken);

    // Assert
    Assert.True(resolved);
  }

  [Fact]
  public async Task Handle_ReturnsFalseWhenIncidentRemainsRejected() {
    // Arrange
    _processor.Process(_source).Throws<InvalidObservationPriceException>();

    // Act
    bool resolved = await _handler.Handle(
      new(_observedOn), TestContext.Current.CancellationToken);

    // Assert
    Assert.False(resolved);
  }

  [Fact]
  public async Task Handle_ReturnsFalseAfterPartialSuccess() {
    // Arrange
    RawProductObservation invalid = _source with { Name = "Invalid" };
    _processor.Process(invalid).Throws<InvalidObservationPriceException>();
    _incidents.GetUnresolvedAsync(_observedOn, Arg.Any<CancellationToken>())
      .Returns([
        _incident,
        _incident with { Id = Guid.CreateVersion7(), Sources = [invalid] }
      ]);

    // Act
    bool resolved = await _handler.Handle(
      new(_observedOn), TestContext.Current.CancellationToken);

    // Assert
    Assert.False(resolved);
  }
}