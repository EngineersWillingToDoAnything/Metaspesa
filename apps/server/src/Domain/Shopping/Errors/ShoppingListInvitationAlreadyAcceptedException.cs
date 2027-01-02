namespace Metaspesa.Domain.Shopping.Errors;

public sealed class ShoppingListInvitationAlreadyAcceptedException : ShoppingDomainException {
  public const string ErrorCode = "ShoppingList.Invitation.AlreadyAccepted";
  public const string ErrorMessage = "This shopping list invitation has already been accepted.";

  public ShoppingListInvitationAlreadyAcceptedException() : base(ErrorCode, ErrorMessage) { }
  public ShoppingListInvitationAlreadyAcceptedException(string message) : base(ErrorCode, message) { }
  public ShoppingListInvitationAlreadyAcceptedException(string message, Exception innerException)
    : base(ErrorCode, message, innerException) { }
}