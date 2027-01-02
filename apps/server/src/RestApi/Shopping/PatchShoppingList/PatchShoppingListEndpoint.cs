using Metaspesa.Application.Shopping;
using Metaspesa.Domain.Shopping;
using Metaspesa.RestApi.Security;

namespace Metaspesa.RestApi.Shopping.PatchShoppingList;

internal static class PatchShoppingListEndpoint {
  public static IEndpointRouteBuilder MapPatchShoppingListEndpoint(
    this IEndpointRouteBuilder endpoints
  ) {
    endpoints.MapPatch("/{listId:guid}", PatchAsync)
      .WithName("PatchShoppingList")
      .Produces(StatusCodes.Status204NoContent)
      .ProducesProblem(StatusCodes.Status400BadRequest)
      .Produces(StatusCodes.Status401Unauthorized)
      .Produces(StatusCodes.Status403Forbidden)
      .ProducesProblem(StatusCodes.Status404NotFound)
      .ProducesProblem(StatusCodes.Status500InternalServerError)
      .AddEndpointFilter<AllowedOriginFilter>();
    return endpoints;
  }

  /// <summary>Edit shopping list details.</summary>
  /// <remarks>Update any supplied list details for an owned list. A supplied name must be non-blank. Requires the Shopper or CatalogAdmin role.</remarks>
  /// <param name="listId">ID of the shopping list to update.</param>
  /// <param name="request">List details to update.</param>
  /// <param name="context">Authenticated request context.</param>
  /// <param name="handler">Update shopping list use case.</param>
  /// <param name="cancellationToken">Request cancellation token.</param>
  /// <response code="204">List details updated; no response body.</response>
  /// <response code="400">The list ID, name or appearance is invalid.</response>
  /// <response code="404">The list was not found.</response>
  /// <response code="401">No valid authentication token was provided.</response>
  /// <response code="403">The Shopper or CatalogAdmin role is required.</response>
  /// <response code="500">An unexpected server or database failure occurred.</response>
  internal static async Task<IResult> PatchAsync(
    Guid listId,
    PatchShoppingListRequest request,
    HttpContext context,
    UpdateShoppingList.Handler handler,
    CancellationToken cancellationToken
  ) {
    var command = new UpdateShoppingList.Command(
      new AuthenticatedShopper(context.User).Id,
      listId,
      new UpdateShoppingListParams(request.Name, request.Icon, request.Color)
    );
    await handler.Handle(command, cancellationToken);
    return Results.NoContent();
  }
}