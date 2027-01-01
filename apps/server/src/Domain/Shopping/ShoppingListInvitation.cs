using Metaspesa.Domain.Identity;
using Metaspesa.Domain.SharedKernel;
using Metaspesa.Domain.Shopping.Errors;
using Metaspesa.Domain.Shopping.Events;

namespace Metaspesa.Domain.Shopping;

public sealed class ShoppingListInvitation : AggregateRoot {
  public ShoppingListInvitationId Id { get; }

  private readonly ShoppingListId _listId;
  private readonly UserId _senderId;
  private readonly UserId _recipientId;
  private readonly DateTimeOffset _expiresAt;
  private InvitationStatus _status;
  private bool _seen;

  private ShoppingListInvitation(
    ShoppingListInvitationId id,
    ShoppingListId listId,
    UserId senderId,
    UserId recipientId,
    DateTimeOffset expiresAt,
    InvitationStatus status,
    bool seen
  ) {
    Id = id;
    _listId = listId;
    _senderId = senderId;
    _recipientId = recipientId;
    _expiresAt = expiresAt;
    _status = status;
    _seen = seen;
  }

  public static ShoppingListInvitation Create(
    Guid listId, Guid senderId, Guid recipientId, DateTimeOffset sentAt
  ) {
    return new ShoppingListInvitation(
      ShoppingListInvitationId.Create(Uid.Create()),
      ShoppingListId.Create(listId),
      UserId.Create(senderId),
      UserId.Create(recipientId),
      sentAt.AddDays(1),
      InvitationStatus.Pending,
      false);
  }

  public static ShoppingListInvitation Rehydrate(ShoppingListInvitationPrimitives primitives) {
    ArgumentNullException.ThrowIfNull(primitives);

    return new ShoppingListInvitation(
      new ShoppingListInvitationId(primitives.Id),
      new ShoppingListId(primitives.ListId),
      new UserId(primitives.SenderId),
      new UserId(primitives.RecipientId),
      new DateTimeOffset(primitives.ExpiresAt),
      (InvitationStatus)primitives.Status,
      primitives.Seen);
  }

  public ShoppingListInvitationPrimitives ToPrimitives() {
    return new ShoppingListInvitationPrimitives(
      Id.Value,
      _listId.Value,
      _senderId.Value,
      _recipientId.Value,
      _expiresAt.UtcDateTime,
      (int)_status,
      _seen);
  }

  public void Accept(
    Guid actingShopperId, DateTimeOffset now
  ) {
    EnsureCanRespond(actingShopperId, now);
    _status = InvitationStatus.Accepted;

    var domainEvent = new ShoppingListInvitationAccepted(
      _listId.Value, _recipientId.Value, now);
    Record(domainEvent);
  }

  public void Decline(
    Guid actingShopperId, DateTimeOffset now
  ) {
    EnsureCanRespond(actingShopperId, now);
    _status = InvitationStatus.Declined;
  }

  public void ResolveAfterAcceptance(
    Guid listId, Guid recipientId, DateTimeOffset acceptedAt
  ) {
    EnsureIsForList(listId);
    EnsureCanRespond(recipientId, acceptedAt);

    _status = InvitationStatus.Resolved;
  }

  private void EnsureIsForList(Guid listId) {
    if (_listId.Value != listId) {
      throw new ShoppingListInvitationListMismatchException();
    }
  }

  public void MarkSeen(Guid actingShopperId) {
    EnsureIsRecipient(actingShopperId);
    _seen = true;
  }

  public bool IsPending(DateTimeOffset now) =>
    _status == InvitationStatus.Pending && _expiresAt > now;

  public bool WasAccepted() => _status == InvitationStatus.Accepted;

  public bool WasDeclined() => _status == InvitationStatus.Declined;

  public bool WasResolved() => _status == InvitationStatus.Resolved;

  public bool WasSeen() => _seen;

  private void EnsureCanRespond(
    Guid actingShopperId, DateTimeOffset now
  ) {
    EnsureIsRecipient(actingShopperId);
    if (_status != InvitationStatus.Pending) {
      throw new ShoppingListInvitationAlreadyResolvedException();
    }
    if (_expiresAt <= now) {
      throw new ShoppingListInvitationExpiredException();
    }
  }

  private void EnsureIsRecipient(Guid actingShopperId) {
    if (_recipientId.Value != actingShopperId) {
      throw new InvalidShoppingListInvitationRecipientException();
    }
  }
}

public sealed record ShoppingListInvitationPrimitives(
  Guid Id,
  Guid ListId,
  Guid SenderId,
  Guid RecipientId,
  DateTime ExpiresAt,
  int Status,
  bool Seen
);
