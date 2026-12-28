namespace Metaspesa.RestApi.Shopping.GetShoppingLists;

/// <summary>Shopping list identity and display information.</summary>
/// <param name="Id">Stable shopping list ID.</param>
/// <param name="Name">List name.</param>
internal sealed record ShoppingListSummaryResponse(
  Guid Id,
  string Name);