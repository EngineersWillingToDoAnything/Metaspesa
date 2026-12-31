using Metaspesa.Application.Shopping;
using Metaspesa.RestApi.Security;

namespace Metaspesa.RestApi.Shopping.RemoveShoppingItem;

internal static class RemoveShoppingItemEndpoint {
  public static IEndpointRouteBuilder MapRemoveShoppingItemEndpoint(
    this IEndpointRouteBuilder endpoints
  ) {
    endpoints.MapDelete("/{listId:guid}/items/{shoppingItemId:guid}", RemoveItemAsync)
      .WithName("RemoveShoppingItem")
      .Produces(StatusCodes.Status204NoContent)
      .ProducesProblem(StatusCodes.Status400BadRequest)
      .Produces(StatusCodes.Status401Unauthorized)
      .Produces(StatusCodes.Status403Forbidden)
      .ProducesProblem(StatusCodes.Status404NotFound)
      .ProducesProblem(StatusCodes.Status500InternalServerError)
      .AddEndpointFilter<AllowedOriginFilter>();
    return endpoints;
  }

  /// <summary>Remove a shopping item.</summary>
  /// <remarks>Remove an item from an owned shopping list. Requires the Shopper or CatalogAdmin role.</remarks>
  /// <param name="listId">ID of the shopping list containing the item.</param>
  /// <param name="shoppingItemId">ID of the shopping item.</param>
  /// <param name="context">Authenticated request context.</param>
  /// <param name="handler">Remove item use case.</param>
  /// <param name="cancellationToken">Request cancellation token.</param>
  /// <response code="204">Item removed; no response body.</response>
  /// <response code="400">The list or shopping item ID is invalid.</response>
  /// <response code="401">No valid authentication token was provided.</response>
  /// <response code="403">The Shopper or CatalogAdmin role is required.</response>
  /// <response code="404">The list or item was not found.</response>
  /// <response code="500">An unexpected server or database failure occurred.</response>
  internal static async Task<IResult> RemoveItemAsync(
    Guid listId, Guid shoppingItemId, HttpContext context,
    RemoveItem.Handler handler, CancellationToken cancellationToken
  ) {
    await handler.Handle(new RemoveItem.Command(
      new AuthenticatedShopper(context.User).Id, listId, shoppingItemId),
      cancellationToken);
    return Results.NoContent();
  }
}