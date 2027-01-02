using Metaspesa.Domain.Shopping;

namespace Metaspesa.Domain.UnitTests.Shopping;

public class ShoppingListAppearanceTests {
  [Fact]
  public void Update_ChangesOnlyTheIcon() {
    // Arrange
    var appearance = ShoppingListAppearance.Create("Weekly", "cart", "green");
    var changes = new UpdateShoppingListParams(null, "bag", null);

    // Act
    ShoppingListAppearance updated = appearance.Update(changes);

    // Assert
    Assert.Equal(ShoppingListAppearance.Create("Weekly", "bag", "green"), updated);
  }

  [Fact]
  public void Update_ChangesOnlyTheColor() {
    // Arrange
    var appearance = ShoppingListAppearance.Create("Weekly", "cart", "green");
    var changes = new UpdateShoppingListParams(null, null, "purple");

    // Act
    ShoppingListAppearance updated = appearance.Update(changes);

    // Assert
    Assert.Equal(ShoppingListAppearance.Create("Weekly", "cart", "purple"), updated);
  }

  [Fact]
  public void Update_ChangesOnlyTheName() {
    // Arrange
    var appearance = ShoppingListAppearance.Create("Weekly", "cart", "green");
    var changes = new UpdateShoppingListParams("Pantry", null, null);

    // Act
    ShoppingListAppearance updated = appearance.Update(changes);

    // Assert
    Assert.Equal(ShoppingListAppearance.Create("Pantry", "cart", "green"), updated);
  }
}