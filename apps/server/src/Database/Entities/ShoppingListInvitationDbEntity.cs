using Metaspesa.Domain.Shopping;

namespace Metaspesa.Database.Entities;

internal sealed class ShoppingListInvitationDbEntity {
  public Guid Id { get; set; }
  public Guid ListId { get; set; }
  public Guid SenderId { get; set; }
  public Guid RecipientId { get; set; }
  public DateTimeOffset ExpiresAt { get; set; }
  public InvitationStatus Status { get; set; }
  public bool Seen { get; set; }

  public ShoppingListDbEntity List { get; set; } = null!;
  public UserDbEntity Sender { get; set; } = null!;
  public UserDbEntity Recipient { get; set; } = null!;

  public ShoppingListInvitation ToAggregate() {
    var primitives = new ShoppingListInvitationPrimitives(
      Id,
      ListId,
      SenderId,
      RecipientId,
      ExpiresAt.UtcDateTime,
      (int)Status,
      Seen);

    return ShoppingListInvitation.Rehydrate(primitives);
  }
}