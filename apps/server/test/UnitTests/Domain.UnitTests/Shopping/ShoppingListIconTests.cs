using Metaspesa.Domain.Shopping;
using Metaspesa.Domain.Shopping.Errors;

namespace Metaspesa.Domain.UnitTests.Shopping;

public class ShoppingListIconTests {
  [Theory]
  [InlineData("home")]
  [InlineData("pin")]
  [InlineData("bag")]
  [InlineData("cart")]
  public void Create_KeepsASupportedIcon(string value) {
    // Act
    var icon = ShoppingListIcon.Create(value);

    // Assert
    Assert.Equal(value, icon.Value);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("star")]
  public void Create_RejectsAnInvalidIcon(string? value) {
    // Act
    void create() => ShoppingListIcon.Create(value!);

    // Assert
    Assert.Throws<InvalidShoppingListIconException>(create);
  }
}