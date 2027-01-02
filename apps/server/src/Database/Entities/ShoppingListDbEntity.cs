using Metaspesa.Domain.Shopping;

namespace Metaspesa.Database.Entities;

internal class ShoppingListDbEntity {
  public Guid Id { get; set; }
  public string Name { get; set; } = null!;
  public string Icon { get; set; } = null!;
  public string Color { get; set; } = null!;
  public DateTime? DeletedAt { get; set; }

  public ICollection<ShoppingItemDbEntity> Items { get; set; } = [];
  public ICollection<ShoppingListOwnershipDbEntity> Ownerships { get; set; } = [];
  public ICollection<PurchaseDbEntity> Purchases { get; set; } = [];

  public ShoppingList ToAggregate() {
    var primitives = new ShoppingListPrimitives(
      Id,
      Name,
      Icon,
      Color,
      DeletedAt,
      [.. Ownerships.Select(ownership => ownership.UserUid)],
      [.. Items.Select(item => item.ToPrimitives())]
    );

    return ShoppingList.Rehydrate(primitives);
  }
}