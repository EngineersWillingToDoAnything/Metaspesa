namespace Metaspesa.Domain.Shopping.Errors;

public sealed class ShoppingListInvitationNotFoundException : ShoppingDomainException {
  public const string ErrorCode = "ShoppingList.Invitation.NotFound";
  public const string ErrorMessage = "Shopping list invitation not found.";

  public ShoppingListInvitationNotFoundException() : base(ErrorCode, ErrorMessage) { }
  public ShoppingListInvitationNotFoundException(string message) : base(ErrorCode, message) { }
  public ShoppingListInvitationNotFoundException(string message, Exception innerException)
    : base(ErrorCode, message, innerException) { }
}