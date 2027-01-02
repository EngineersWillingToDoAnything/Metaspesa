namespace Metaspesa.RestApi.Shopping.PatchShoppingList;

/// <summary>Shopping list details.</summary>
/// <param name="Name">Optional new name for the list. When supplied it must be non-blank.</param>
/// <param name="Icon">Optional icon: home, pin, bag or cart.</param>
/// <param name="Color">Optional color: green, blue, orange or purple.</param>
internal sealed record PatchShoppingListRequest(string? Name = null, string? Icon = null, string? Color = null);