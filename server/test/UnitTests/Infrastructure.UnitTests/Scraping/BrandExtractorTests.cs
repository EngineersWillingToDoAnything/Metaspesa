using Metaspesa.Infrastructure.Scraping.Processing;
using Microsoft.Extensions.Options;

namespace Metaspesa.Infrastructure.UnitTests.Scraping;

public sealed class BrandExtractorTests {
  [Theory]
  [InlineData("Auchan Leche", "Alcampo", "Leche")]
  [InlineData("ALCAMPO CULTIVAMOS LO BUENO Leche", "Alcampo", "Leche")]
  [InlineData("Deliplus Jabón", "Hacendado", "Jabón")]
  [InlineData("hacendado Leche", "Hacendado", "Leche")]
  [InlineData("Leche Hacendado", "Hacendado", "Leche")]
  [InlineData("Brand Long Queso", "Brand Long", "Queso")]
  [InlineData("Coca-Cola Refresco", "Coca-Cola", "Refresco")]
  [InlineData("OH MY CHEESE! Queso", "OH MY CHEESE!", "Queso")]
  public void Extract_ResolvesBrandAndRemovesItFromName(
    string name, string brand, string expectedName
  ) {
    // Arrange
    BrandExtractor extractor = CreateExtractor();
    var expected = new ExtractedBrand(expectedName, brand);

    // Act
    ExtractedBrand result = extractor.Extract(name);

    // Assert
    Assert.Equal(expected, result);
  }

  [Theory]
  [InlineData("Mystery Leche")]
  [InlineData("SuperHacendado Leche")]
  public void Extract_PreservesNameWhenBrandIsNotRecognized(string name) {
    // Arrange
    BrandExtractor extractor = CreateExtractor();
    var expected = new ExtractedBrand(name, null);

    // Act
    ExtractedBrand result = extractor.Extract(name);

    // Assert
    Assert.Equal(expected, result);
  }

  private static BrandExtractor CreateExtractor() {
    var settings = new ProductProcessingOptions {
      KnownBrands = [
        "Alcampo", "Hacendado", "Brand", "Brand Long", "Coca-Cola", "OH MY CHEESE!"
      ],
      BrandAliases = new Dictionary<string, string[]> {
        ["Alcampo"] = ["Alcampo Cultivamos lo Bueno", "Auchan"],
        ["Hacendado"] = ["Deliplus"],
      },
    };
    return new BrandExtractor(Options.Create(settings));
  }
}