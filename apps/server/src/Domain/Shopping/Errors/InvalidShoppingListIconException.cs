namespace Metaspesa.Domain.Shopping.Errors;

public sealed class InvalidShoppingListIconException : ShoppingDomainException {
  public InvalidShoppingListIconException()
    : base("ShoppingList.Icon.Invalid", "Choose a supported shopping list icon.") { }
  public InvalidShoppingListIconException(string message) : base(message) { }
  public InvalidShoppingListIconException(string message, Exception innerException)
    : base(message, innerException) { }
}