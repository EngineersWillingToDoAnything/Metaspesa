namespace Metaspesa.Domain.Shopping.Errors;

public sealed class ShoppingListInvitationExpiredException : ShoppingDomainException {
  public const string ErrorCode = "ShoppingList.Invitation.Expired";
  public const string ErrorMessage = "This shopping list invitation has expired.";

  public ShoppingListInvitationExpiredException() : base(ErrorCode, ErrorMessage) { }
  public ShoppingListInvitationExpiredException(string message) : base(ErrorCode, message) { }
  public ShoppingListInvitationExpiredException(string message, Exception innerException)
    : base(ErrorCode, message, innerException) { }
}