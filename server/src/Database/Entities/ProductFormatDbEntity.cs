using System.Collections.Immutable;
using Metaspesa.Domain.Markets;

namespace Metaspesa.Database.Entities;

internal class ProductFormatDbEntity {
  public Guid Id { get; set; }
  public Guid ProductId { get; set; }
  public decimal Quantity { get; set; }
  public string UnitOfMeasure { get; set; } = null!;
  public string ImageUrl { get; set; } = null!;
  public DateOnly LastObservedOn { get; set; }

  public ProductDbEntity Product { get; set; } = null!;
  public ICollection<PriceSnapshotDbEntity> PriceSnapshots { get; set; } = [];
  public ICollection<ShoppingItemDbEntity> ShoppingItems { get; set; } = [];

  public ProductFormatPrimitives ToPrimitives(DateOnly? historyFrom) {
    return new ProductFormatPrimitives(
      Id,
      Quantity,
      UnitOfMeasure,
      ImageUrl,
      LastObservedOn,
      MapSnapshotsToPrimitives(),
      [],
      historyFrom);
  }

  public ImmutableArray<PriceSnapshotPrimitives> MapSnapshotsToPrimitives() => [
    .. PriceSnapshots.OrderByDescending(snapshot => snapshot.ObservedOn)
      .ThenByDescending(snapshot => snapshot.Id)
      .Select(snapshot => snapshot.ToPrimitives())
  ];
}