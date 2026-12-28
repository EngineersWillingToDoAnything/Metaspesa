namespace Metaspesa.RestApi.Shopping.CreateShoppingList;

/// <summary>Details for a new named shopping list.</summary>
/// <param name="Name">Required non-blank list name. Surrounding whitespace is trimmed.</param>
internal sealed record CreateShoppingListRequest(string Name);