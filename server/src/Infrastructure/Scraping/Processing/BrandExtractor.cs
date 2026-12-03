using System.Collections.Immutable;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;

namespace Metaspesa.Infrastructure.Scraping.Processing;

internal sealed class BrandExtractor {
  private sealed record BrandRule(string Brand, Regex Pattern);
  private sealed record AliasRule(
    string Brand, ImmutableArray<Regex> Patterns);
  private readonly ImmutableArray<BrandRule> _brands;
  private readonly ImmutableArray<AliasRule> _aliases;

  public BrandExtractor(IOptions<ProductProcessingOptions> options) {
    ProductProcessingOptions settings = options.Value;

    _brands = [.. settings.KnownBrands
      .OrderByDescending(brand => brand.Length)
      .Select(brand => new BrandRule(brand, CreatePattern(brand)))];

    _aliases = [.. settings.BrandAliases.Select(pair => new AliasRule(
      pair.Key, [.. pair.Value.Select(CreatePattern)]))];
  }

  public ExtractedBrand Extract(string name) {
    string simplified = Simplify(name);

    BrandRule? rule = _brands.FirstOrDefault(
      candidate => candidate.Pattern.IsMatch(simplified));

    return rule is null
      ? new ExtractedBrand(simplified, null)
      : new ExtractedBrand(
        rule.Pattern.Replace(simplified, "").Trim(),
        rule.Brand);
  }

  private string Simplify(string name) {
    AliasRule? rule = _aliases.FirstOrDefault(candidate =>
      candidate.Patterns.Any(pattern => pattern.IsMatch(name)));
    if (rule is null) {
      return name;
    }
    foreach (Regex pattern in rule.Patterns) {
      name = pattern.Replace(name, _ => rule.Brand);
    }
    return name;
  }

  private static Regex CreatePattern(string value) {
    return new Regex(@"(?<!\w)" + Regex.Escape(value) + @"(?!\w)",
      RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
      TimeSpan.FromSeconds(1));
  }
}

internal sealed record ExtractedBrand(string ProductName, string? BrandName);