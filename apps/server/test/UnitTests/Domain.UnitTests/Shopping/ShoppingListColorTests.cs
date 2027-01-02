using Metaspesa.Domain.Shopping;
using Metaspesa.Domain.Shopping.Errors;

namespace Metaspesa.Domain.UnitTests.Shopping;

public class ShoppingListColorTests {
  [Theory]
  [InlineData("green")]
  [InlineData("blue")]
  [InlineData("orange")]
  [InlineData("purple")]
  public void Create_KeepsASupportedColor(string value) {
    // Act
    var color = ShoppingListColor.Create(value);

    // Assert
    Assert.Equal(value, color.Value);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("red")]
  public void Create_RejectsAnInvalidColor(string? value) {
    // Act
    void create() => ShoppingListColor.Create(value!);

    // Assert
    Assert.Throws<InvalidShoppingListColorException>(create);
  }
}