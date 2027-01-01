namespace Metaspesa.Domain.Shopping.Errors;

public sealed class ShoppingListInvitationSenderNotOwnerException : ShoppingDomainException {
  public const string ErrorCode = "ShoppingList.Invitation.Sender.NotOwner";
  public const string ErrorMessage = "Only a shopping list owner can send an invitation.";

  public ShoppingListInvitationSenderNotOwnerException() : base(ErrorCode, ErrorMessage) { }
  public ShoppingListInvitationSenderNotOwnerException(string message) : base(ErrorCode, message) { }
  public ShoppingListInvitationSenderNotOwnerException(string message, Exception innerException)
    : base(ErrorCode, message, innerException) { }
}