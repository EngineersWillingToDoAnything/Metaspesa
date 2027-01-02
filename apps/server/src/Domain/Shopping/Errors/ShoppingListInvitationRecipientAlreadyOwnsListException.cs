namespace Metaspesa.Domain.Shopping.Errors;

public sealed class ShoppingListInvitationRecipientAlreadyOwnsListException : ShoppingDomainException {
  public const string ErrorCode = "ShoppingList.Invitation.Recipient.AlreadyOwnsList";
  public const string ErrorMessage = "This Shopper already owns the shopping list.";

  public ShoppingListInvitationRecipientAlreadyOwnsListException() : base(ErrorCode, ErrorMessage) { }
  public ShoppingListInvitationRecipientAlreadyOwnsListException(string message) : base(ErrorCode, message) { }
  public ShoppingListInvitationRecipientAlreadyOwnsListException(string message, Exception innerException)
    : base(ErrorCode, message, innerException) { }
}