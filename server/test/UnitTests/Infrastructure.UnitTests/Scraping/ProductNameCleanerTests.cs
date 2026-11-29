using Metaspesa.Infrastructure.Scraping.Processing;

namespace Metaspesa.Infrastructure.UnitTests.Scraping;

public sealed class ProductNameCleanerTests {
  [Theory]
  [InlineData("Arándanos 125 g", "Arándanos")]
  [InlineData("Arándanos, tarrina de 125 g-", "Arándanos")]
  [InlineData("Fresón tarrina de 500 g.", "Fresón")]
  [InlineData("Naranjas de zumo malla 5 kg.", "Naranjas de zumo")]
  [InlineData("Plátano bandeja", "Plátano")]
  [InlineData("Naranja malla de 2kg.", "Naranja")]
  [InlineData("Papaya bolsa 1 kilogramo aproximadamente", "Papaya")]
  [InlineData("Compota pack 4 uds. x100 g.", "Compota")]
  [InlineData("Compota pack de 3 uds.x 120 g.", "Compota")]
  [InlineData("Vino botella de 75 cl.", "Vino")]
  [InlineData("Detergente 40 lav 2 Kg.", "Detergente")]
  [InlineData("Suavizante 172 lavados + 25%, 3,87 L.",
    "Suavizante + 25%")]
  public void Clean_RemovesPackagingAndQuantity(
    string name, string expected
  ) {
    // Arrange
    var cleaner = new ProductNameCleaner();

    // Act
    string result = cleaner.Clean(name);

    // Assert
    Assert.Equal(expected, result);
  }

  [Fact]
  public void Clean_SanitizesUnicodeAndControls() {
    // Arrange
    var cleaner = new ProductNameCleaner();
    const string name = "Cafe\u0301\u0001\u2615 500 g";

    // Act
    string result = cleaner.Clean(name);

    // Assert
    Assert.Equal("Café", result);
  }
}