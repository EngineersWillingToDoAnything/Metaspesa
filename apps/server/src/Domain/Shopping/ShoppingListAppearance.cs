namespace Metaspesa.Domain.Shopping;

internal sealed record ShoppingListAppearance {
  public ShoppingListName Name { get; }
  public ShoppingListIcon Icon { get; }
  public ShoppingListColor Color { get; }

  private ShoppingListAppearance(ShoppingListName name, ShoppingListIcon icon, ShoppingListColor color) {
    Name = name;
    Icon = icon;
    Color = color;
  }

  public static ShoppingListAppearance Create(
    string name, string icon, string color
  ) {
    return new ShoppingListAppearance(
      ShoppingListName.Create(name),
      ShoppingListIcon.Create(icon),
      ShoppingListColor.Create(color));
  }

  public static ShoppingListAppearance Rehydrate(
    string name, string icon, string color
  ) {
    return new ShoppingListAppearance(
      new ShoppingListName(name),
      new ShoppingListIcon(icon),
      new ShoppingListColor(color));
  }

  public ShoppingListAppearance Update(UpdateShoppingListParams changes) {
    return new ShoppingListAppearance(
      changes.Name is null ? Name : ShoppingListName.Create(changes.Name),
      changes.Icon is null ? Icon : ShoppingListIcon.Create(changes.Icon),
      changes.Color is null ? Color : ShoppingListColor.Create(changes.Color));
  }
}