namespace Metaspesa.Domain.Shopping.Errors;

public sealed class InvalidShoppingListInvitationRecipientException : ShoppingDomainException {
  public const string ErrorCode = "ShoppingList.Invitation.Recipient.Invalid";
  public const string ErrorMessage = "Only the addressed Shopper can respond to this invitation.";

  public InvalidShoppingListInvitationRecipientException() : base(ErrorCode, ErrorMessage) { }
  public InvalidShoppingListInvitationRecipientException(string message) : base(ErrorCode, message) { }
  public InvalidShoppingListInvitationRecipientException(string message, Exception innerException)
    : base(ErrorCode, message, innerException) { }
}