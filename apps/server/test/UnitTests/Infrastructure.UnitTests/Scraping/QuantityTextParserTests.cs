using System.Globalization;
using Metaspesa.Infrastructure.Scraping.Processing;

namespace Metaspesa.Infrastructure.UnitTests.Scraping;

public sealed class QuantityTextParserTests {
  [Theory]
  [InlineData("2g", "2", "g")]
  [InlineData("10kg", "10", "kg")]
  [InlineData("1.1g", "1.1", "g")]
  [InlineData("1,1g", "1.1", "g")]
  [InlineData("1 kilogramo", "1", "kilogramo")]
  [InlineData("1 kilogramos", "1", "kilogramos")]
  [InlineData("1 kilo", "1", "kilo")]
  [InlineData("1 kilos", "1", "kilos")]
  [InlineData("500 gramos", "500", "gramos")]
  [InlineData("500 gramo", "500", "gramo")]
  [InlineData("500 gr", "500", "gr")]
  [InlineData("2 mg", "2", "mg")]
  [InlineData("1 litros", "1", "litros")]
  [InlineData("1 litro", "1", "litro")]
  [InlineData("40 lavados", "40", "lavados")]
  [InlineData("40 lav", "40", "lav")]
  [InlineData("250 ml", "250", "ml")]
  [InlineData("75 cl", "75", "cl")]
  [InlineData("1 L", "1", "L")]
  [InlineData("4 ud", "4", "ud")]
  [InlineData("4 ud.", "4", "ud.")]
  [InlineData("4 uds", "4", "uds")]
  [InlineData("4 uds.", "4", "uds.")]
  [InlineData("4 unidad", "4", "unidad")]
  [InlineData("4 unidades", "4", "unidades")]
  [InlineData("10 ds", "10", "ds")]
  [InlineData("6 x 1 L", "1", "L")]
  [InlineData("al peso", "1", "kg")]
  [InlineData("bandeja", "1", "unit")]
  [InlineData("", "1", "unit")]
  [InlineData(null, "1", "unit")]
  public void Parse_ExtractsAmountAndOriginalUnit(
    string? text, string amount, string unit
  ) {
    // Arrange
    var parser = new QuantityTextParser();
    var expected = new ExtractedQuantity(
      decimal.Parse(amount, CultureInfo.InvariantCulture), unit);

    // Act
    ExtractedQuantity result = parser.Parse(text);

    // Assert
    Assert.Equal(expected, result);
  }
}