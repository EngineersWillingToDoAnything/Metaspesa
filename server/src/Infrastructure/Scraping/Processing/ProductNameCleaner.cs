using System.Text.RegularExpressions;

namespace Metaspesa.Infrastructure.Scraping.Processing;

internal sealed partial class ProductNameCleaner {
  private readonly Regex _quantityPattern = QuantityPattern();
  private const string Packaging =
    @"(?:(?:tarrina|malla|botella|bolsa|bandeja) (?:de )?|"
    + @"(?:pack (?:de )?)?(?:\d+ )(?:uds?\. ?)?x ?)?";
  private const string Amount = @"\d+(?:[.,]\d+)?";
  private const string Units =
    @" ?(?:(?:(?:k(?:ilo)?|" +
    @"c(?:enti)?|m)?(?:l(?:itros?)?|" +
    @"g(?:r(?:amos?)?)?)" +
    @"(?: aproximadamente)?|uds?|ds)(?:[^\w\s]|$)|lav(?:ados)?)";

  public string Clean(string name) {
    string sanitized = TextSanitizer.Sanitize(name);
    return _quantityPattern.Replace(sanitized, "").Trim();
  }

  [GeneratedRegex(
    @",? (?:" + Packaging + Amount + Units + @"|bandeja|al peso)",
    RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 1000)]
  private static partial Regex QuantityPattern();
}