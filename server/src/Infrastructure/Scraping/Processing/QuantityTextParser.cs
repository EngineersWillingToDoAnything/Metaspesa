using System.Globalization;
using System.Text.RegularExpressions;

namespace Metaspesa.Infrastructure.Scraping.Processing;

internal sealed partial class QuantityTextParser {
  private readonly Regex _quantityPattern = QuantityPattern();
  private const string Amount = @"(?<quantity>\d+(?:[.,]\d+)?)\s*";
  private const string Units =
    @"(?<unit>kilogramos?|kilos?|kg|gramos?|gr|mg|g|"
    + @"litros?|lav(?:ados)?|ml|cl|l|uds?\.?|unidad(?:es)?|ds)(?![a-z])";

  public ExtractedQuantity Parse(string? text) {
    string rawQuantity = TextSanitizer.Sanitize(text ?? "").Trim();
    Match match = _quantityPattern.Match(rawQuantity);
    if (!match.Success) {
      return string.Equals(rawQuantity, "al peso", StringComparison.OrdinalIgnoreCase)
        ? new ExtractedQuantity(1m, "kg")
        : new ExtractedQuantity(1m, "unit");
    }

    string unit = match.Groups["unit"].Value;
    string quantity = match.Groups["quantity"].Value.Replace(',', '.');
    decimal amount = decimal.Parse(
      quantity, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
    return new ExtractedQuantity(amount, unit);
  }

  [GeneratedRegex(Amount + Units,
    RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 1000)]
  private static partial Regex QuantityPattern();
}

internal sealed record ExtractedQuantity(
  decimal Quantity, string UnitOfMeasure);