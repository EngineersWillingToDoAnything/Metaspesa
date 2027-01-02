using System.Collections.Immutable;
using Metaspesa.Domain.Identity;
using Metaspesa.Domain.SharedKernel;
using Metaspesa.Domain.Shopping.Errors;
using Metaspesa.Domain.Shopping.Events;

namespace Metaspesa.Domain.Shopping;

public record AddItemsParams(Guid ProductFormatUid, int Amount, bool IsChecked);

public sealed class ShoppingList : AggregateRoot {
  private ShoppingListAppearance _appearance;
  private readonly DateTime? _deletedAt;
  private readonly List<UserId> _ownerIds;
  private readonly List<ShoppingItem> _items;

  public ShoppingListId Id { get; }

  private ShoppingList(
    ShoppingListId id,
    ShoppingListAppearance appearance,
    IEnumerable<UserId> ownerIds,
    IEnumerable<ShoppingItem> items,
    DateTime? deletedAt
  ) : base() {
    Id = id;
    _ownerIds = [.. ownerIds];
    _appearance = appearance;
    _deletedAt = deletedAt;
    _items = [.. items];
  }

  public static ShoppingList Create(CreateShoppingListParams details) {
    ArgumentNullException.ThrowIfNull(details);

    var id = ShoppingListId.Create(Uid.Create());
    var ownerId = UserId.Create(details.OwnerId);
    var appearance = ShoppingListAppearance.Create(
      details.Name, details.Icon, details.Color);
    return new ShoppingList(id, appearance, [ownerId], [], null);
  }

  public static ShoppingList Rehydrate(ShoppingListPrimitives primitives) {
    ArgumentNullException.ThrowIfNull(primitives);

    var appearance = ShoppingListAppearance.Rehydrate(
        primitives.Name, primitives.Icon, primitives.Color);
    return new ShoppingList(
      new ShoppingListId(primitives.Id),
      appearance,
      primitives.OwnerIds.Select(id => new UserId(id)),
      primitives.Items.Select(ShoppingItem.Rehydrate),
      primitives.DeletedAt);
  }

  public ShoppingListPrimitives ToPrimitives() {
    ImmutableArray<Guid> ownerIds = [.. _ownerIds.Select(owner => owner.Value)];
    ImmutableArray<ShoppingItemPrimitives> items = [..
      _items.Select(item => item.ToPrimitives())
    ];

    return new ShoppingListPrimitives(
      Id.Value,
      _appearance.Name.Value,
      _appearance.Icon.Value,
      _appearance.Color.Value,
      _deletedAt,
      ownerIds,
      items);
  }

  public void Update(UpdateShoppingListParams changes) {
    ArgumentNullException.ThrowIfNull(changes);
    _appearance = _appearance.Update(changes);
  }

  public void Invite(Guid senderId, Guid recipientId, DateTimeOffset sentAt) {
    EnsureSenderCanSendInvitation(senderId);
    EnsureRecipientDoesNotOwnList(recipientId);

    var domainEvent = new ShoppingListInvitationRequested(
      Id.Value, senderId, recipientId, sentAt);
    Record(domainEvent);
  }

  private void EnsureSenderCanSendInvitation(Guid senderId) {
    if (!IsOwnedBy(senderId)) {
      throw new ShoppingListInvitationSenderNotOwnerException();
    }
  }

  private void EnsureRecipientDoesNotOwnList(Guid recipientId) {
    if (IsOwnedBy(recipientId)) {
      throw new ShoppingListInvitationRecipientAlreadyOwnsListException();
    }
  }

  public void GrantOwnership(Guid recipientId) {
    if (!IsOwnedBy(recipientId)) {
      _ownerIds.Add(UserId.Create(recipientId));
    }
  }

  public void AddItems(IEnumerable<AddItemsParams> items) {
    ArgumentNullException.ThrowIfNull(items);
    AddItemsParams[] additions = [.. items];
    EnsureIsNotEmpty(additions);
    EnsureNoDuplicates(additions);

    ShoppingItem[] preparedItems = [.. additions.Select(ShoppingItem.Create)];
    _items.AddRange(preparedItems);
  }

  public void UpdateItem(
    Guid shoppingItemId, int? amount, bool? isChecked
  ) {
    ShoppingItem item = FindItem(shoppingItemId);
    item.Update(amount, isChecked);
  }

  public void RemoveItem(Guid shoppingItemId, DateTime deletedAt) {
    ShoppingItem item = FindItem(shoppingItemId);
    item.Delete(deletedAt);
  }

  public Guid Checkout(Guid buyerId, DateTime checkoutAt) {
    EnsureBuyerCanCheckoutList(buyerId);

    var itemsToCheckout = _items.Where(item => item.CanBeCheckedOut()).ToList();
    if (itemsToCheckout.Count == 0) {
      throw new EmptyCheckoutException();
    }

    foreach (ShoppingItem item in itemsToCheckout) {
      item.Update(null, false);
    }

    CheckedOutItem[] checkedOutItems = [.. itemsToCheckout
      .Select(item => item.CreateCheckedOutItem())
    ];
    var checkedOutEvent = new ShoppingListCheckedOut(
      Uid.Create(),
      Id.Value,
      buyerId,
      checkoutAt,
      checkedOutItems);
    Record(checkedOutEvent);
    return checkedOutEvent.CheckoutId;
  }

  private void EnsureBuyerCanCheckoutList(Guid buyerId) {
    if (!_ownerIds.Any(ownerId => ownerId.Value == buyerId)) {
      throw new BuyerDoNotOwnListException(Id, buyerId);
    }
  }

  private ShoppingItem FindItem(Guid shoppingItemId) {
    return _items.FirstOrDefault(item =>
      !item.WasDeleted() && item.Id.Value == shoppingItemId) ??
    throw new ShoppingItemNotFoundException(shoppingItemId);
  }

  private static void EnsureIsNotEmpty(IEnumerable<AddItemsParams> items) {
    if (!items.Any()) {
      throw new EmptyShoppingItemsException();
    }
  }

  private void EnsureNoDuplicates(IEnumerable<AddItemsParams> items) {
    ShoppingItem[] activeItems = [.. _items.Where(item => !item.WasDeleted())];
    var formatIds = new HashSet<Guid>();

    foreach (AddItemsParams item in items) {
      bool duplicatedInBatch = !formatIds.Add(item.ProductFormatUid);
      bool alreadyInList = activeItems.Any(existing => existing.ReferencesSameFormat(item));
      if (duplicatedInBatch || alreadyInList) {
        throw new DuplicateShoppingItemException(item.ProductFormatUid);
      }
    }
  }

  public bool HasAppearance(string icon, string color) =>
    _appearance.Icon.Value == icon && _appearance.Color.Value == color;

  public bool IsNamed(string name) => _appearance.Name.Value == name;

  public bool IsOwnedBy(Guid ownerId) {
    return _ownerIds.Any(owner => owner.Value == ownerId);
  }

  public bool WasDeleted() => _deletedAt is not null;

  public int CountActiveItems() => _items.Count(item => !item.WasDeleted());

  public bool IncludesItem(AddItemsParams item) {
    return _items.Any(existing =>
      !existing.WasDeleted() && existing.MatchesItem(item));
  }

  public bool HasRemovedItem(AddItemsParams item, DateTime deletedAt) {
    return _items.Any(existing =>
      existing.WasDeletedAt(deletedAt) && existing.MatchesItem(item));
  }

  public Guid ItemIdFor(AddItemsParams item) {
    ShoppingItem shoppingItem = _items.Single(existing =>
      !existing.WasDeleted() && existing.ReferencesSameFormat(item));

    return shoppingItem.Id.Value;
  }
}

public sealed record ShoppingListPrimitives(
  Guid Id,
  string Name,
  string Icon,
  string Color,
  DateTime? DeletedAt,
  ImmutableArray<Guid> OwnerIds,
  ImmutableArray<ShoppingItemPrimitives> Items
);