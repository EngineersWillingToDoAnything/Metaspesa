using Metaspesa.Domain.Shopping.Errors;

namespace Metaspesa.Domain.Shopping;

public readonly record struct ShoppingListInvitationId {
  public Guid Value { get; }

  public ShoppingListInvitationId(Guid value) {
    Value = value;
  }

  public static ShoppingListInvitationId Create(Guid value) {
    if (value == Guid.Empty) {
      throw new InvalidShoppingListInvitationIdException(value);
    }

    return new ShoppingListInvitationId(value);
  }

  public override string ToString() => Value.ToString();
}