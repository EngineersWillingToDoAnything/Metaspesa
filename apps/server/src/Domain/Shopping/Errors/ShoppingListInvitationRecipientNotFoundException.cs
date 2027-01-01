namespace Metaspesa.Domain.Shopping.Errors;

public sealed class ShoppingListInvitationRecipientNotFoundException : ShoppingDomainException {
  public const string ErrorCode = "ShoppingList.Invitation.Recipient.NotFound";
  public const string ErrorMessage = "No Shopper found with that username.";

  public ShoppingListInvitationRecipientNotFoundException() : base(ErrorCode, ErrorMessage) { }
  public ShoppingListInvitationRecipientNotFoundException(string message) : base(ErrorCode, message) { }
  public ShoppingListInvitationRecipientNotFoundException(string message, Exception innerException)
    : base(ErrorCode, message, innerException) { }
}