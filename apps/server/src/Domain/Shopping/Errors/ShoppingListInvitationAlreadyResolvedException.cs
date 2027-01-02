namespace Metaspesa.Domain.Shopping.Errors;

public sealed class ShoppingListInvitationAlreadyResolvedException : ShoppingDomainException {
  public const string ErrorCode = "ShoppingList.Invitation.AlreadyResolved";
  public const string ErrorMessage = "This shopping list invitation has already been resolved.";

  public ShoppingListInvitationAlreadyResolvedException() : base(ErrorCode, ErrorMessage) { }
  public ShoppingListInvitationAlreadyResolvedException(string message) : base(ErrorCode, message) { }
  public ShoppingListInvitationAlreadyResolvedException(string message, Exception innerException)
    : base(ErrorCode, message, innerException) { }
}