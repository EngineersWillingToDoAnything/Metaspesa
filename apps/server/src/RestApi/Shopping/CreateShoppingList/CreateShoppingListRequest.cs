namespace Metaspesa.RestApi.Shopping.CreateShoppingList;

/// <summary>Details for a new named shopping list.</summary>
/// <param name="Name">Required non-blank list name. Surrounding whitespace is trimmed.</param>
/// <param name="Icon">Required icon: home, pin, bag or cart.</param>
/// <param name="Color">Required color: green, blue, orange or purple.</param>
internal sealed record CreateShoppingListRequest(
  string Name, string Icon, string Color);