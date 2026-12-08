using Metaspesa.Domain.Markets;
using Metaspesa.Domain.Markets.Errors;
using Metaspesa.Domain.SharedKernel;

namespace Metaspesa.Domain.UnitTests.Markets;

public class ProductFormatTests {
  [Fact]
  public void RecordSnapshot_RejectsObservationBeforeLatestConfirmation() {
    // Arrange
    var firstDay = new DateOnly(2026, 7, 28);
    var prepared = new PreparedFormatObservation(
      new ProductFormatIdentity(Quantity.Create(1, "l")),
      2m,
      new Uri("https://example.com/milk.png"));
    var format = ProductFormat.Create(prepared, firstDay);

    // Act
    void action() => format.RecordSnapshot(prepared.Price, firstDay.AddDays(-1));

    // Assert
    Assert.Throws<EarlierPriceObservationException>(action);
  }

  [Fact]
  public void RecordSnapshot_RejectsConflictingPriceOnLatestConfirmedDate() {
    // Arrange
    var firstDay = new DateOnly(2026, 7, 28);
    var prepared = new PreparedFormatObservation(
      new ProductFormatIdentity(Quantity.Create(1, "l")),
      2m,
      new Uri("https://example.com/milk.png"));
    var format = ProductFormat.Create(prepared, firstDay);
    DateOnly confirmedOn = firstDay.AddDays(2);
    format.RecordSnapshot(prepared.Price, confirmedOn);

    // Act
    void action() => format.RecordSnapshot(3m, confirmedOn);

    // Assert
    Assert.Throws<ConflictingPriceObservationException>(action);
  }

  [Fact]
  public void RecordHistoricalSnapshot_RejectsConflictingPriceOnLatestConfirmedDate() {
    // Arrange
    var firstDay = new DateOnly(2026, 7, 28);
    var prepared = new PreparedFormatObservation(
      new ProductFormatIdentity(Quantity.Create(1, "l")),
      2m,
      new Uri("https://example.com/milk.png"));
    var format = ProductFormat.Create(prepared, firstDay);
    DateOnly confirmedOn = firstDay.AddDays(2);
    format.RecordSnapshot(prepared.Price, confirmedOn);

    // Act
    void action() => format.RecordHistoricalSnapshot(3m, confirmedOn);

    // Assert
    Assert.Throws<ConflictingPriceObservationException>(action);
  }

  [Fact]
  public void RecordSnapshot_AcceptsSamePriceOnLatestConfirmedDateWithoutSnapshot() {
    // Arrange
    var firstDay = new DateOnly(2026, 7, 28);
    var prepared = new PreparedFormatObservation(
      new ProductFormatIdentity(Quantity.Create(1, "l")),
      2m,
      new Uri("https://example.com/milk.png"));
    var format = ProductFormat.Create(prepared, firstDay);
    DateOnly confirmedOn = firstDay.AddDays(2);
    format.RecordSnapshot(prepared.Price, confirmedOn);

    // Act
    format.RecordSnapshot(prepared.Price, confirmedOn);

    // Assert
    Assert.Equal(1, format.CountPendingPriceObservations());
  }

  [Fact]
  public void RecordHistoricalSnapshot_AcceptsSamePriceOnLatestConfirmedDateWithoutSnapshot() {
    // Arrange
    var firstDay = new DateOnly(2026, 7, 28);
    var prepared = new PreparedFormatObservation(
      new ProductFormatIdentity(Quantity.Create(1, "l")),
      2m,
      new Uri("https://example.com/milk.png"));
    var format = ProductFormat.Create(prepared, firstDay);
    DateOnly confirmedOn = firstDay.AddDays(2);
    format.RecordSnapshot(prepared.Price, confirmedOn);

    // Act
    format.RecordHistoricalSnapshot(prepared.Price, confirmedOn);

    // Assert
    Assert.Equal(1, format.CountPendingPriceObservations());
  }

  [Fact]
  public void Rehydrate_RestoresLatestConfirmationWithoutSnapshotOnThatDate() {
    // Arrange
    var firstDay = new DateOnly(2026, 7, 28);
    var prepared = new PreparedFormatObservation(
      new ProductFormatIdentity(Quantity.Create(1, "l")),
      2m,
      new Uri("https://example.com/milk.png"));
    var original = ProductFormat.Create(prepared, firstDay);
    original.RecordSnapshot(prepared.Price, firstDay.AddDays(2));
    var restored = ProductFormat.Rehydrate(original.ToPrimitives());

    // Act
    void action() => restored.RecordSnapshot(prepared.Price, firstDay.AddDays(1));

    // Assert
    Assert.Throws<EarlierPriceObservationException>(action);
  }

  [Fact]
  public void RecordHistoricalSnapshot_MaterializesLastConfirmedPriceAfterRecoveredChange() {
    // Arrange
    var firstDay = new DateOnly(2026, 7, 28);
    var prepared = new PreparedFormatObservation(
      new ProductFormatIdentity(Quantity.Create(1, "l")),
      2m,
      new Uri("https://example.com/milk.png"));
    var format = ProductFormat.Create(prepared, firstDay);
    DateOnly confirmedOn = firstDay.AddDays(2);
    format.RecordSnapshot(prepared.Price, confirmedOn);

    // Act
    format.RecordHistoricalSnapshot(3m, firstDay.AddDays(1));

    // Assert
    Assert.True(format.HasPendingPriceObservation(prepared.Price, confirmedOn));
  }

  [Fact]
  public void RecordHistoricalSnapshot_PreservesCurrentPriceForSubsequentUnchangedObservation() {
    // Arrange
    var firstDay = new DateOnly(2026, 7, 28);
    var prepared = new PreparedFormatObservation(
      new ProductFormatIdentity(Quantity.Create(1, "l")),
      2m,
      new Uri("https://example.com/milk.png"));
    var format = ProductFormat.Create(prepared, firstDay);
    format.RecordSnapshot(prepared.Price, firstDay.AddDays(2));

    // Act
    format.RecordHistoricalSnapshot(3m, firstDay.AddDays(1));
    format.RecordSnapshot(prepared.Price, firstDay.AddDays(3));

    // Assert
    Assert.Equal(3, format.CountPendingPriceObservations());
  }

  [Fact]
  public void RecordHistoricalSnapshot_DoesNotMaterializeUnnecessaryBaseline() {
    // Arrange
    var firstDay = new DateOnly(2026, 7, 28);
    var prepared = new PreparedFormatObservation(
      new ProductFormatIdentity(Quantity.Create(1, "l")),
      2m,
      new Uri("https://example.com/milk.png"));
    var format = ProductFormat.Create(prepared, firstDay);
    DateOnly confirmedOn = firstDay.AddDays(2);
    format.RecordSnapshot(prepared.Price, confirmedOn);

    // Act
    format.RecordHistoricalSnapshot(
      prepared.Price, firstDay.AddDays(1));

    // Assert
    Assert.False(format.HasPriceObservation(prepared.Price, confirmedOn));
  }

  [Fact]
  public void RecordHistoricalSnapshot_DoesNotMaterializeBaselineWhenLaterSnapshotPreservesPrice() {
    // Arrange
    var firstDay = new DateOnly(2026, 7, 28);
    var prepared = new PreparedFormatObservation(
      new ProductFormatIdentity(Quantity.Create(1, "l")),
      2m,
      new Uri("https://example.com/milk.png"));
    var format = ProductFormat.Create(prepared, firstDay);
    format.RecordSnapshot(4m, firstDay.AddDays(2));
    format.RecordSnapshot(4m, firstDay.AddDays(3));

    // Act
    format.RecordHistoricalSnapshot(3m, firstDay.AddDays(1));

    // Assert
    Assert.Equal(3, format.CountPendingPriceObservations());
  }

  [Theory]
  [InlineData(2)] // same price
  [InlineData(3)] // different price
  public void RecordHistoricalSnapshot_NewerObservationAdvancesLatestConfirmation(
    decimal recoveredPrice
  ) {
    // Arrange
    var firstDay = new DateOnly(2026, 7, 28);
    var prepared = new PreparedFormatObservation(
      new ProductFormatIdentity(Quantity.Create(1, "l")),
      2m,
      new Uri("https://example.com/milk.png"));
    var format = ProductFormat.Create(prepared, firstDay);

    // Act
    format.RecordHistoricalSnapshot(recoveredPrice, firstDay.AddDays(2));
    void action() => format.RecordSnapshot(recoveredPrice, firstDay.AddDays(1));

    // Assert
    Assert.Throws<EarlierPriceObservationException>(action);
  }

  [Theory]
  [InlineData(2)] // same price
  [InlineData(3)] // different price
  public void RecordHistoricalSnapshot_DoesNotDecreaseLatestConfirmation(
    decimal recoveredPrice
  ) {
    // Arrange
    var firstDay = new DateOnly(2026, 7, 28);
    var prepared = new PreparedFormatObservation(
      new ProductFormatIdentity(Quantity.Create(1, "l")),
      2m,
      new Uri("https://example.com/milk.png"));
    var format = ProductFormat.Create(prepared, firstDay);
    format.RecordSnapshot(prepared.Price, firstDay.AddDays(3));

    // Act
    format.RecordHistoricalSnapshot(recoveredPrice, firstDay.AddDays(1));
    void action() => format.RecordSnapshot(prepared.Price, firstDay.AddDays(2));

    // Assert
    Assert.Throws<EarlierPriceObservationException>(action);
  }

  [Fact]
  public void RecordHistoricalSnapshot_RepeatedRecoveryDoesNotDuplicateBaselineOrRecoveredSnapshot() {
    // Arrange
    var firstDay = new DateOnly(2026, 7, 28);
    var prepared = new PreparedFormatObservation(
      new ProductFormatIdentity(Quantity.Create(1, "l")),
      2m,
      new Uri("https://example.com/milk.png"));
    var format = ProductFormat.Create(prepared, firstDay);
    format.RecordSnapshot(prepared.Price, firstDay.AddDays(2));
    format.RecordHistoricalSnapshot(3m, firstDay.AddDays(1));

    // Act
    format.RecordHistoricalSnapshot(3m, firstDay.AddDays(1));

    // Assert
    Assert.Equal(3, format.CountPendingPriceObservations());
  }

  [Fact]
  public void Rehydrate_RestoresRelativeImageWithoutCreationValidation() {
    // Arrange
    var image = new Uri("legacy/image.png", UriKind.Relative);
    var persisted = new ProductFormatPrimitives(
      Guid.Empty,
      0,
      "legacy",
      image.ToString(),
      default,
      [new PriceSnapshotPrimitives(Guid.Empty, -1m, default)],
      [],
      null);

    // Act
    var format = ProductFormat.Rehydrate(persisted);

    // Assert
    Assert.True(format.IsIllustratedBy(image));
  }

  [Fact]
  public void PrepareObservation_RejectsNullObservation() {
    // Act
    static void action() => ProductFormat.PrepareObservation(null!);

    // Assert
    Assert.Throws<ArgumentNullException>(action);
  }

  [Fact]
  public void Create_AssignsObservedPrice() {
    // Arrange
    var observedOn = new DateOnly(2026, 7, 28);
    var prepared = new PreparedFormatObservation(
      new ProductFormatIdentity(Quantity.Create(1, "l")), 1.99m,
      new Uri("https://example.com/milk.png"));

    // Act
    var format = ProductFormat.Create(prepared, observedOn);

    // Assert
    Assert.True(format.HasPriceObservation(prepared.Price, observedOn));
  }

  [Fact]
  public void Create_PreservesPreparedQuantity() {
    // Arrange
    var observedOn = new DateOnly(2026, 7, 28);
    var prepared = new PreparedFormatObservation(
      new ProductFormatIdentity(Quantity.Create(1, "l")),
      1.99m,
      new Uri("https://example.com/milk.png"));

    // Act
    var format = ProductFormat.Create(prepared, observedOn);

    // Assert
    Assert.Equal(prepared.Identity, format.Identity);
  }

  [Fact]
  public void Create_PreservesPreparedImage() {
    // Arrange
    var observedOn = new DateOnly(2026, 7, 28);
    var prepared = new PreparedFormatObservation(
      new ProductFormatIdentity(Quantity.Create(1, "l")),
      1.99m,
      new Uri("https://example.com/milk.png"));

    // Act
    var format = ProductFormat.Create(prepared, observedOn);

    // Assert
    Assert.True(format.IsIllustratedBy(prepared.ImageUrl));
  }

  [Fact]
  public void Create_TracksInitialSnapshot() {
    // Arrange
    var observedOn = new DateOnly(2026, 7, 28);
    var prepared = new PreparedFormatObservation(
      new ProductFormatIdentity(Quantity.Create(1, "l")),
      1.99m,
      new Uri("https://example.com/milk.png"));

    // Act
    var format = ProductFormat.Create(prepared, observedOn);

    // Assert
    Assert.True(format.HasPendingPriceObservation(prepared.Price, observedOn));
  }

  [Fact]
  public void Rehydrate_AcceptsMissingPersistedImage() {
    // Arrange
    var observedOn = new DateOnly(2026, 7, 28);
    var prepared = new PreparedFormatObservation(
      new ProductFormatIdentity(Quantity.Create(1, "l")),
      1.99m,
      new Uri("https://example.com/milk.png"));
    var original = ProductFormat.Create(prepared, observedOn);

    // Act
    var format = ProductFormat.Rehydrate(original.ToPrimitives() with {
      ImageUrl = null
    });

    // Assert
    Assert.True(format.IsIllustratedBy(null));
  }

  [Fact]
  public void Rehydrate_DoesNotValidatePersistedQuantity() {
    // Arrange
    var observedOn = new DateOnly(2026, 7, 28);
    var prepared = new PreparedFormatObservation(
      new ProductFormatIdentity(Quantity.Create(1, "l")),
      1.99m,
      new Uri("https://example.com/milk.png"));
    var original = ProductFormat.Create(prepared, observedOn);
    var legacyQuantity = new Quantity(0, new UnitOfMeasure("legacy"));
    ProductFormatPrimitives persisted = original.ToPrimitives() with {
      Quantity = 0,
      UnitOfMeasure = "legacy"
    };

    // Act
    var format = ProductFormat.Rehydrate(persisted);

    // Assert
    Assert.Equal(legacyQuantity, format.Identity.Quantity);
  }

  [Fact]
  public void RecordSnapshot_ReplacesLatestSnapshot_WhenPriceChanges() {
    // Arrange
    var observedOn = new DateOnly(2026, 7, 28);
    var prepared = new PreparedFormatObservation(
      new ProductFormatIdentity(Quantity.Create(1, "l")),
      1.99m,
      new Uri("https://example.com/milk.png"));
    var format = ProductFormat.Create(prepared, observedOn);
    DateOnly later = observedOn.AddDays(1);
    decimal laterPrice = 2.49m;

    // Act
    format.RecordSnapshot(laterPrice, later);

    // Assert
    Assert.True(format.HasPriceObservation(laterPrice, later));
  }

  [Theory]
  [InlineData(0)]
  [InlineData(1)]
  public void RecordSnapshot_PreservesLatestSnapshot_WhenPriceIsUnchanged(
    int daysLater
  ) {
    // Arrange
    var observedOn = new DateOnly(2026, 7, 28);
    var prepared = new PreparedFormatObservation(
      new ProductFormatIdentity(Quantity.Create(1, "l")),
      1.99m,
      new Uri("https://example.com/milk.png"));
    var format = ProductFormat.Create(prepared, observedOn);
    DateOnly incoming = observedOn.AddDays(daysLater);

    // Act
    format.RecordSnapshot(prepared.Price, incoming);

    // Assert
    Assert.True(format.HasPriceObservation(prepared.Price, observedOn));
  }

  [Theory]
  [InlineData(1.99)] // Same price
  [InlineData(2.49)] // Different price
  public void RecordSnapshot_RejectsEarlierObservation(decimal price) {
    // Arrange
    var observedOn = new DateOnly(2026, 7, 28);
    var prepared = new PreparedFormatObservation(
      new ProductFormatIdentity(Quantity.Create(1, "l")),
      1.99m,
      new Uri("https://example.com/milk.png"));
    var format = ProductFormat.Create(prepared, observedOn);
    DateOnly earlier = observedOn.AddDays(-1);

    // Act
    void action() => format.RecordSnapshot(price, earlier);

    // Assert
    Assert.Throws<EarlierPriceObservationException>(action);
  }

  [Fact]
  public void RecordSnapshot_RejectsConflictingPriceAtSameTime() {
    // Arrange
    var observedOn = new DateOnly(2026, 7, 28);
    var prepared = new PreparedFormatObservation(
      new ProductFormatIdentity(Quantity.Create(1, "l")),
      1.99m,
      new Uri("https://example.com/milk.png"));
    var format = ProductFormat.Create(prepared, observedOn);

    // Act
    void action() => format.RecordSnapshot(2.49m, observedOn);

    // Assert
    Assert.Throws<ConflictingPriceObservationException>(action);
  }

  [Fact]
  public void RecordSnapshot_TracksNewSnapshot() {
    // Arrange
    var observedOn = new DateOnly(2026, 7, 28);
    var prepared = new PreparedFormatObservation(
      new ProductFormatIdentity(Quantity.Create(1, "l")), 1.99m,
      new Uri("https://example.com/milk.png"));
    var format = ProductFormat.Create(prepared, observedOn);

    DateOnly later = observedOn.AddDays(1);
    decimal laterPrice = 2.49m;

    // Act
    format.RecordSnapshot(laterPrice, later);

    // Assert
    Assert.True(format.HasPendingPriceObservation(laterPrice, later));
  }

  [Fact]
  public void RecordSnapshot_RetainsEveryPendingSnapshot() {
    // Arrange
    var observedOn = new DateOnly(2026, 7, 28);
    var prepared = new PreparedFormatObservation(
      new ProductFormatIdentity(Quantity.Create(1, "l")), 1.99m,
      new Uri("https://example.com/milk.png"));
    var format = ProductFormat.Create(prepared, observedOn);

    format.RecordSnapshot(2.49m, observedOn.AddDays(1));

    // Act
    format.RecordSnapshot(2.99m, observedOn.AddDays(2));

    // Assert
    Assert.True(format.HasPendingPriceObservation(2.49m, observedOn.AddDays(1)));
    Assert.True(format.HasPendingPriceObservation(2.99m, observedOn.AddDays(2)));
  }

  [Theory]
  [InlineData(0)]
  [InlineData(1)]
  public void RecordSnapshot_DoesNotTrackSnapshot_WhenPriceIsUnchanged(
    int daysLater
  ) {
    // Arrange
    var observedOn = new DateOnly(2026, 7, 28);
    var prepared = new PreparedFormatObservation(
      new ProductFormatIdentity(Quantity.Create(1, "l")), 1.99m,
      new Uri("https://example.com/milk.png"));
    var format = ProductFormat.Create(prepared, observedOn);

    DateOnly incoming = observedOn.AddDays(daysLater);

    // Act
    format.RecordSnapshot(prepared.Price, incoming);

    // Assert
    Assert.Equal(1, format.CountPendingPriceObservations());
  }

  [Theory]
  [InlineData(-1)]
  [InlineData(0)]
  public void RecordSnapshot_PreservesPendingSnapshots_WhenObservationIsRejected(
    int daysLater
  ) {
    // Arrange
    var observedOn = new DateOnly(2026, 7, 28);
    var prepared = new PreparedFormatObservation(
      new ProductFormatIdentity(Quantity.Create(1, "l")), 1.99m,
      new Uri("https://example.com/milk.png"));
    var format = ProductFormat.Create(prepared, observedOn);

    DateOnly incoming = observedOn.AddDays(daysLater);

    // Act
    _ = Record.Exception(() => format.RecordSnapshot(2.49m, incoming));

    // Assert
    Assert.Equal(1, format.CountPendingPriceObservations());
  }

  [Fact]
  public void Rehydrate_RecordsNoPendingSnapshots() {
    // Arrange
    var observedOn = new DateOnly(2026, 7, 28);
    var prepared = new PreparedFormatObservation(
      new ProductFormatIdentity(Quantity.Create(1, "l")), 1.99m,
      new Uri("https://example.com/milk.png"));
    var format = ProductFormat.Create(prepared, observedOn);

    // Act
    var restored = ProductFormat.Rehydrate(format.ToPrimitives());

    // Assert
    Assert.Equal(0, restored.CountPendingPriceObservations());
  }

  [Fact]
  public void Rehydrate_PreservesState() {
    // Arrange
    var observedOn = new DateOnly(2026, 7, 28);
    var prepared = new PreparedFormatObservation(
      new ProductFormatIdentity(Quantity.Create(1, "l")), 1.99m,
      new Uri("https://example.com/milk.png"));
    var original = ProductFormat.Create(prepared, observedOn);

    // Act
    var restored = ProductFormat.Rehydrate(original.ToPrimitives());

    // Assert
    Assert.Equivalent(original, restored);
  }

  [Fact]
  public void RecordHistoricalSnapshot_InsertsSnapshotBetweenStoredPrices() {
    // Arrange
    var firstDay = new DateOnly(2026, 7, 28);
    var prepared = new PreparedFormatObservation(
      new ProductFormatIdentity(Quantity.Create(1, "l")),
      2m,
      new Uri("https://example.com/milk.png"));
    var format = ProductFormat.Create(prepared, firstDay);
    format.RecordSnapshot(4m, firstDay.AddDays(4));

    // Act
    format.RecordHistoricalSnapshot(3m, firstDay.AddDays(2));

    // Assert
    Assert.True(format.HasPendingPriceObservation(3m, firstDay.AddDays(2)));
  }

  [Fact]
  public void RecordHistoricalSnapshot_InsertsEarlierSnapshotEvenWhenNextPriceMatches() {
    // Arrange
    var firstDay = new DateOnly(2026, 7, 28);
    var prepared = new PreparedFormatObservation(
      new ProductFormatIdentity(Quantity.Create(1, "l")),
      2m,
      new Uri("https://example.com/milk.png"));
    var format = ProductFormat.Create(prepared, firstDay);

    // Act
    format.RecordHistoricalSnapshot(2m, firstDay.AddDays(-2));

    // Assert
    Assert.True(format.HasPendingPriceObservation(2m, firstDay.AddDays(-2)));
  }

  [Fact]
  public void RecordHistoricalSnapshot_PreservesLatestPriceForSubsequentIngestion() {
    // Arrange
    var firstDay = new DateOnly(2026, 7, 28);
    var prepared = new PreparedFormatObservation(
      new ProductFormatIdentity(Quantity.Create(1, "l")),
      2m,
      new Uri("https://example.com/milk.png"));
    var format = ProductFormat.Create(prepared, firstDay);
    format.RecordSnapshot(4m, firstDay.AddDays(4));

    // Act
    format.RecordHistoricalSnapshot(3m, firstDay.AddDays(2));
    format.RecordSnapshot(4m, firstDay.AddDays(5));

    // Assert
    Assert.Equal(3, format.CountPendingPriceObservations());
  }

  [Fact]
  public void RecordHistoricalSnapshot_DoesNotDuplicateExistingHistoricalSnapshot() {
    // Arrange
    var firstDay = new DateOnly(2026, 7, 28);
    var prepared = new PreparedFormatObservation(
      new ProductFormatIdentity(Quantity.Create(1, "l")),
      2m,
      new Uri("https://example.com/milk.png"));
    var format = ProductFormat.Create(prepared, firstDay);
    format.RecordSnapshot(4m, firstDay.AddDays(4));

    // Act
    format.RecordHistoricalSnapshot(2m, firstDay);

    // Assert
    Assert.Equal(2, format.CountPendingPriceObservations());
  }

  [Fact]
  public void RecordHistoricalSnapshot_RejectsConflictWithEarlierStoredSnapshot() {
    // Arrange
    var firstDay = new DateOnly(2026, 7, 28);
    var prepared = new PreparedFormatObservation(
      new ProductFormatIdentity(Quantity.Create(1, "l")),
      2m,
      new Uri("https://example.com/milk.png"));
    var format = ProductFormat.Create(prepared, firstDay);
    format.RecordSnapshot(4m, firstDay.AddDays(4));

    // Act
    void action() => format.RecordHistoricalSnapshot(3m, firstDay);

    // Assert
    Assert.Throws<ConflictingPriceObservationException>(action);
  }

  [Fact]
  public void RecordHistoricalSnapshot_DoesNotSuppressConflictWhenPrecedingPriceMatches() {
    // Arrange
    var firstDay = new DateOnly(2026, 7, 28);
    var prepared = new PreparedFormatObservation(
      new ProductFormatIdentity(Quantity.Create(1, "l")),
      2m,
      new Uri("https://example.com/milk.png"));
    var format = ProductFormat.Create(prepared, firstDay);
    format.RecordSnapshot(4m, firstDay.AddDays(4));

    // Act
    void action() => format.RecordHistoricalSnapshot(2m, firstDay.AddDays(4));

    // Assert
    Assert.Throws<ConflictingPriceObservationException>(action);
  }

  [Fact]
  public void RecordHistoricalSnapshot_SuppressesPriceMatchingPrecedingSnapshot() {
    // Arrange
    var firstDay = new DateOnly(2026, 7, 28);
    var prepared = new PreparedFormatObservation(
      new ProductFormatIdentity(Quantity.Create(1, "l")),
      2m,
      new Uri("https://example.com/milk.png"));
    var format = ProductFormat.Create(prepared, firstDay);
    format.RecordSnapshot(4m, firstDay.AddDays(4));

    // Act
    format.RecordHistoricalSnapshot(2m, firstDay.AddDays(2));

    // Assert
    Assert.Equal(2, format.CountPendingPriceObservations());
  }

  [Fact]
  public void RecordHistoricalSnapshot_KeepsLaterSnapshotWhenRecoveredPriceMatchesIt() {
    // Arrange
    var firstDay = new DateOnly(2026, 7, 28);
    var prepared = new PreparedFormatObservation(
      new ProductFormatIdentity(Quantity.Create(1, "l")),
      2m,
      new Uri("https://example.com/milk.png"));
    var format = ProductFormat.Create(prepared, firstDay);
    format.RecordSnapshot(4m, firstDay.AddDays(4));

    // Act
    format.RecordHistoricalSnapshot(4m, firstDay.AddDays(2));

    // Assert
    Assert.True(format.HasPriceObservation(4m, firstDay.AddDays(4)));
  }

  [Fact]
  public void RecordHistoricalSnapshot_UsesNearestPrecedingSnapshotAfterOutOfOrderInsertions() {
    // Arrange
    var firstDay = new DateOnly(2026, 7, 28);
    var prepared = new PreparedFormatObservation(
      new ProductFormatIdentity(Quantity.Create(1, "l")),
      2m,
      new Uri("https://example.com/milk.png"));
    var format = ProductFormat.Create(prepared, firstDay);
    format.RecordSnapshot(4m, firstDay.AddDays(4));
    format.RecordHistoricalSnapshot(3m, firstDay.AddDays(2));

    // Act
    format.RecordHistoricalSnapshot(3m, firstDay.AddDays(3));

    // Assert
    Assert.Equal(3, format.CountPendingPriceObservations());
  }

  [Fact]
  public void RecordHistoricalSnapshot_NormalizesIncomingPriceBeforeMatchingHistory() {
    // Arrange
    var firstDay = new DateOnly(2026, 7, 28);
    var prepared = new PreparedFormatObservation(
      new ProductFormatIdentity(Quantity.Create(1, "l")),
      2m,
      new Uri("https://example.com/milk.png"));
    var format = ProductFormat.Create(prepared, firstDay);
    format.RecordSnapshot(4m, firstDay.AddDays(4));

    // Act
    format.RecordHistoricalSnapshot(2.004m, firstDay);

    // Assert
    Assert.Equal(2, format.CountPendingPriceObservations());
  }

  [Fact]
  public void RecordHistoricalSnapshot_RequiresCompleteHistory() {
    // Arrange
    var firstDay = new DateOnly(2026, 7, 28);
    var prepared = new PreparedFormatObservation(
      new ProductFormatIdentity(Quantity.Create(1, "l")),
      2m,
      new Uri("https://example.com/milk.png"));
    var format = ProductFormat.Create(prepared, firstDay);
    format = ProductFormat.Rehydrate(format.ToPrimitives() with { HistoryFrom = null });

    // Act
    void action() => format.RecordHistoricalSnapshot(3m, firstDay.AddDays(-1));

    // Assert
    Assert.Throws<InsufficientPriceHistoryException>(action);
  }

  [Fact]
  public void RecordHistoricalSnapshot_ClassifiesObservationOutsideRestoredRange() {
    // Arrange
    var observedOn = new DateOnly(2001, 1, 20);
    var prepared = new PreparedFormatObservation(
      new ProductFormatIdentity(Quantity.Create(1, "l")),
      2m,
      new Uri("https://example.com/milk.png"));
    var original = ProductFormat.Create(prepared, observedOn);
    var format = ProductFormat.Rehydrate(original.ToPrimitives() with { HistoryFrom = observedOn });

    // Act
    void action() => format.RecordHistoricalSnapshot(3m, observedOn.AddDays(-1));

    // Assert
    Assert.Throws<InsufficientPriceHistoryException>(action);
  }
}