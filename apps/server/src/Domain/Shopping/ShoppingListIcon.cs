using System.Collections.Immutable;
using Metaspesa.Domain.Shopping.Errors;

namespace Metaspesa.Domain.Shopping;

internal readonly record struct ShoppingListIcon {
  private static readonly ImmutableArray<string> AcceptedValues = [
    "home", "pin", "bag", "cart"
  ];

  public string Value { get; }

  public ShoppingListIcon(string value) {
    Value = value;
  }

  public static ShoppingListIcon Create(string value) {
    if (!AcceptedValues.Contains(value)) {
      throw new InvalidShoppingListIconException();
    }

    return new ShoppingListIcon(value);
  }
}