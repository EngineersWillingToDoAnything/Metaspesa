using System.Collections.Immutable;
using Metaspesa.Domain.Shopping.Errors;

namespace Metaspesa.Domain.Shopping;

internal readonly record struct ShoppingListColor {
  private static readonly ImmutableArray<string> AcceptedValues = [
    "green", "blue", "orange", "purple"
  ];

  public string Value { get; }

  public ShoppingListColor(string value) {
    Value = value;
  }

  public static ShoppingListColor Create(string value) {
    if (!AcceptedValues.Contains(value)) {
      throw new InvalidShoppingListColorException();
    }

    return new ShoppingListColor(value);
  }
}