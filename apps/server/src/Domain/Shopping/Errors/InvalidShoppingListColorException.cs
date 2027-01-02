namespace Metaspesa.Domain.Shopping.Errors;

public sealed class InvalidShoppingListColorException : ShoppingDomainException {
  public InvalidShoppingListColorException()
    : base("ShoppingList.Color.Invalid", "Choose a supported shopping list color.") { }
  public InvalidShoppingListColorException(string message) : base(message) { }
  public InvalidShoppingListColorException(string message, Exception innerException)
    : base(message, innerException) { }
}