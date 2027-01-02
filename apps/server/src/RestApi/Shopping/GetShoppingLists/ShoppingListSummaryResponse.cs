namespace Metaspesa.RestApi.Shopping.GetShoppingLists;

/// <summary>Shopping list identity and display information.</summary>
/// <param name="Id">Stable shopping list ID.</param>
/// <param name="Name">List name.</param>
/// <param name="Icon">List icon.</param>
/// <param name="Color">List color.</param>
/// <param name="ItemCount">Number of active item rows.</param>
/// <param name="CoOwnerLabels">Display names or usernames of the other owners.</param>
internal sealed record ShoppingListSummaryResponse(
  Guid Id,
  string Name,
  string Icon,
  string Color,
  int ItemCount,
  IReadOnlyCollection<string> CoOwnerLabels);