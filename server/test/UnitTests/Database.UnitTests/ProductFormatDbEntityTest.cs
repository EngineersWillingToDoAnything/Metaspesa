using System.Collections.Immutable;
using Metaspesa.Database.Entities;
using Metaspesa.Domain.Markets;

namespace Metaspesa.Database.UnitTests;

public static class ProductFormatDbEntityTest {
  [Fact]
  public static void ToPrimitives_MapsFormatAndLatestPriceObservation() {
    // Arrange
    var snapshot = new PriceSnapshotDbEntity {
      Id = Guid.CreateVersion7(),
      PriceAmount = 1.99m,
      ObservedOn = new DateOnly(2026, 7, 28),
    };
    var entity = new ProductFormatDbEntity {
      Id = Guid.CreateVersion7(),
      Quantity = 1000,
      UnitOfMeasure = "ml",
      ImageUrl = "https://example.com/milk.png",
      LastObservedOn = snapshot.ObservedOn.AddDays(2),
      PriceSnapshots = [snapshot],
    };
    var expected = new ProductFormatPrimitives(
      entity.Id,
      entity.Quantity,
      entity.UnitOfMeasure,
      entity.ImageUrl,
      entity.LastObservedOn,
      [new PriceSnapshotPrimitives(snapshot.Id, snapshot.PriceAmount, snapshot.ObservedOn)],
      [],
      null);

    // Act
    ProductFormatPrimitives actual = entity.ToPrimitives(null);

    // Assert
    Assert.Equivalent(expected, actual, strict: true);
  }

  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public static void ToPrimitives_SelectsLatestObservationRegardlessOfCollectionOrder(
    bool latestFirst
  ) {
    // Arrange
    var latest = new PriceSnapshotDbEntity {
      Id = Guid.CreateVersion7(),
      PriceAmount = 2.49m,
      ObservedOn = new DateOnly(2026, 7, 29),
    };
    var earlier = new PriceSnapshotDbEntity {
      Id = Guid.CreateVersion7(),
      PriceAmount = 1.99m,
      ObservedOn = latest.ObservedOn.AddDays(-1),
    };
    var entity = new ProductFormatDbEntity {
      Id = Guid.CreateVersion7(),
      Quantity = 1000,
      UnitOfMeasure = "ml",
      ImageUrl = "https://example.com/milk.png",
      PriceSnapshots = latestFirst ? [latest, earlier] : [earlier, latest],
    };
    var expected = new PriceSnapshotPrimitives(
      latest.Id, latest.PriceAmount, latest.ObservedOn);

    // Act
    ProductFormatPrimitives actual = entity.ToPrimitives(null);

    // Assert
    Assert.Equal(expected, actual.History[0]);
  }

  [Fact]
  public static void ToPriceHistory_MapsEveryStoredObservation() {
    // Arrange
    var earlier = new PriceSnapshotDbEntity {
      Id = Guid.CreateVersion7(),
      PriceAmount = 2m,
      ObservedOn = new DateOnly(2026, 7, 28)
    };
    var latest = new PriceSnapshotDbEntity {
      Id = Guid.CreateVersion7(),
      PriceAmount = 4m,
      ObservedOn = earlier.ObservedOn.AddDays(4)
    };
    var entity = new ProductFormatDbEntity {
      Id = Guid.CreateVersion7(),
      Quantity = 1m,
      UnitOfMeasure = "l",
      ImageUrl = "https://example.com/milk.png",
      PriceSnapshots = [latest, earlier]
    };
    PriceSnapshotPrimitives[] expected = [
      new(latest.Id, latest.PriceAmount, latest.ObservedOn),
      new(earlier.Id, earlier.PriceAmount, earlier.ObservedOn)
    ];

    // Act
    ImmutableArray<PriceSnapshotPrimitives> actual = entity.MapSnapshotsToPrimitives();

    // Assert
    Assert.Equal(expected, actual);
  }

  [Fact]
  public static void ToPrimitives_SelectsHighestSnapshotIdWhenDatesMatch() {
    // Arrange
    var earlierId = new PriceSnapshotDbEntity {
      Id = Guid.Parse("00000000-0000-0000-0000-000000000001"),
      PriceAmount = 2m,
      ObservedOn = new DateOnly(2026, 7, 28)
    };
    var laterId = new PriceSnapshotDbEntity {
      Id = Guid.Parse("00000000-0000-0000-0000-000000000002"),
      PriceAmount = 4m,
      ObservedOn = earlierId.ObservedOn
    };
    var entity = new ProductFormatDbEntity {
      Id = Guid.CreateVersion7(),
      Quantity = 1m,
      UnitOfMeasure = "l",
      ImageUrl = "https://example.com/milk.png",
      PriceSnapshots = [earlierId, laterId]
    };
    var expected = new PriceSnapshotPrimitives(
      laterId.Id, laterId.PriceAmount, laterId.ObservedOn);

    // Act
    ProductFormatPrimitives actual = entity.ToPrimitives(null);

    // Assert
    Assert.Equal(expected, actual.History[0]);
  }
}