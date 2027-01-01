namespace Metaspesa.Domain.Shopping.Errors;

public sealed class ShoppingListInvitationListMismatchException : ShoppingDomainException {
  public const string ErrorCode = "ShoppingList.Invitation.List.Mismatch";
  public const string ErrorMessage = "The shopping list does not match this invitation.";

  public ShoppingListInvitationListMismatchException() : base(ErrorCode, ErrorMessage) { }
  public ShoppingListInvitationListMismatchException(string message) : base(ErrorCode, message) { }
  public ShoppingListInvitationListMismatchException(string message, Exception innerException)
    : base(ErrorCode, message, innerException) { }
}