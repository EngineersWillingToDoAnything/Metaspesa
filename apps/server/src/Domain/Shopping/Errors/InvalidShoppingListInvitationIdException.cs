namespace Metaspesa.Domain.Shopping.Errors;

public class InvalidShoppingListInvitationIdException : ShoppingDomainException {
  private const string ErrorCode = "ShoppingList.Invitation.Id.Invalid";

  public InvalidShoppingListInvitationIdException() : base(ErrorCode, "The shopping list invitation ID is invalid.") { }
  public InvalidShoppingListInvitationIdException(Guid value)
    : base(ErrorCode, $"Shopping list invitation ID '{value}' is invalid.") { }
  public InvalidShoppingListInvitationIdException(string message) : base(ErrorCode, message) { }
  public InvalidShoppingListInvitationIdException(string message, Exception innerException)
    : base(ErrorCode, message, innerException) { }
}