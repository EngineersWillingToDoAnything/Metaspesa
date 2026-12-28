namespace Metaspesa.RestApi.Shopping.GetShoppingList;

/// <summary>Shopping list and its current items.</summary>
/// <param name="Id">Stable shopping list ID.</param>
/// <param name="Name">List name.</param>
/// <param name="Items">Items in the list; empty when it has no items.</param>
internal sealed record ShoppingListResponse(
  Guid Id,
  string Name,
  IReadOnlyCollection<ShoppingItemResponse> Items);