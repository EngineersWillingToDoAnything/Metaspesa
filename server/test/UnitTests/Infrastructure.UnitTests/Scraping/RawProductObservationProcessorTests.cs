using System.Globalization;
using Metaspesa.Application.Abstractions.Markets;
using Metaspesa.Application.Abstractions.Markets.Errors;
using Metaspesa.Infrastructure.Scraping.Processing;
using Microsoft.Extensions.Options;

namespace Metaspesa.Infrastructure.UnitTests.Scraping;

public sealed class RawProductObservationProcessorTests {
  private readonly RawProductObservationProcessor _processor;

  public RawProductObservationProcessorTests() {
    var settings = new ProductProcessingOptions {
      KnownBrands = ["Hacendado"],
    };
    _processor = new RawProductObservationProcessor(
      new QuantityTextParser(),
      new ProductNameCleaner(),
      new BrandExtractor(Options.Create(settings)),
      new UnitOfMeasureNormalizer());
  }

  [Fact]
  public void Process_PreservesObservationWhenBrandCannotBeExtracted() {
    // Arrange
    RawProductObservation raw = Observation() with { Name = "Mystery Leche" };
    var expected = new ProcessedProductObservation(
      raw.Name, null, 1.25m, 1m, "L", new Uri(raw.ImageUrl));

    // Act
    ProcessedProductObservation result = _processor.Process(raw);

    // Assert
    Assert.Equal(expected, result);
  }

  [Theory]
  [InlineData("1.25", "en-US")]
  [InlineData("1,25", "en-US")]
  [InlineData("1.25", "es-ES")]
  [InlineData("1,25 €", "es-ES")]
  public void Process_ParsesPricesIndependentlyOfCulture(
    string price, string culture
  ) {
    // Arrange
    CultureInfo previous = CultureInfo.CurrentCulture;
    CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
    RawProductObservation raw = Observation() with { PriceText = price };
    try {
      // Act
      ProcessedProductObservation result = _processor.Process(raw);

      // Assert
      Assert.Equal(1.25m, result.Price);
    } finally {
      CultureInfo.CurrentCulture = previous;
    }
  }

  [Fact]
  public void Process_RejectsInvalidPriceWithoutGuessing() {
    // Arrange
    RawProductObservation raw = Observation() with { PriceText = "unknown" };

    // Act
    InvalidObservationPriceException error = Assert.Throws<InvalidObservationPriceException>(
      () => _processor.Process(raw));

    // Assert
    Assert.Equal("The observation price 'unknown' cannot be parsed.", error.Message);
  }

  [Fact]
  public void Process_ClassifiesOverflowingPrice() {
    // Arrange
    RawProductObservation raw = Observation() with { PriceText = new string('9', 40) };

    // Act
    InvalidObservationPriceException error = Assert.Throws<InvalidObservationPriceException>(
      () => _processor.Process(raw));

    // Assert
    Assert.Equal("Market.Observation.InvalidPrice", error.Code);
  }

  [Theory]
  [InlineData("")]
  [InlineData("/milk.jpg")]
  public void Process_ClassifiesInvalidImage(string image) {
    // Arrange
    RawProductObservation raw = Observation() with { ImageUrl = image };

    // Act
    InvalidObservationImageException error = Assert.Throws<InvalidObservationImageException>(
      () => _processor.Process(raw));

    // Assert
    Assert.Equal("Market.Observation.InvalidImage", error.Code);
    Assert.Equal($"The observation image URL '{image}' is invalid.", error.Message);
  }

  [Fact]
  public void Process_LeavesOriginalFieldsUntouched() {
    // Arrange
    RawProductObservation raw = Observation() with {
      Name = "  Hacendado Leche  ",
      PriceText = " 1,25 € ",
      QuantityText = null
    };
    RawProductObservation expected = raw with { };

    // Act
    _processor.Process(raw);

    // Assert
    Assert.Equal(expected, raw);
  }

  private static RawProductObservation Observation() {
    return new RawProductObservation(
      Name: "Hacendado Leche",
      PriceText: "1.25",
      Category: "Lácteos",
      Subcategory: "Leche",
      ImageUrl: "https://example.com/milk.jpg",
      QuantityText: "1 L");
  }
}