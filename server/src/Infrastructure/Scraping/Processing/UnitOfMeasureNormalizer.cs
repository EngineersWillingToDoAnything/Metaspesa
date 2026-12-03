using System.Collections.Frozen;
using System.Diagnostics.CodeAnalysis;

namespace Metaspesa.Infrastructure.Scraping.Processing;

internal sealed class UnitOfMeasureNormalizer {
  private readonly FrozenDictionary<string, string> _aliases =
    new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) {
      ["gr"] = "g",
      ["gramo"] = "g",
      ["gramos"] = "g",
      ["kilo"] = "kg",
      ["kilos"] = "kg",
      ["kilogramo"] = "kg",
      ["kilogramos"] = "kg",
      ["litro"] = "l",
      ["litros"] = "l",
      ["ud"] = "unit",
      ["ud."] = "unit",
      ["uds"] = "unit",
      ["uds."] = "unit",
      ["unidad"] = "unit",
      ["unidades"] = "unit",
      ["lav"] = "wash",
      ["lavados"] = "wash",
      ["ds"] = "dose",
    }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

  [return: NotNullIfNotNull(nameof(unit))]
  public string? Normalize(string? unit) {
    return unit is not null &&
      _aliases.TryGetValue(unit.Trim(), out string? normalized)
      ? normalized
      : unit;
  }
}