using Metaspesa.Application.Abstractions.Shopping;
using Metaspesa.RestApi.Security;
using Microsoft.AspNetCore.Http.HttpResults;
using static Metaspesa.Application.Shopping.GetShoppingListSharing;

namespace Metaspesa.RestApi.Shopping.GetShoppingListSharing;

internal static class GetShoppingListSharingEndpoint {
  public static void MapGetShoppingListSharingEndpoint(this RouteGroupBuilder lists) {
    lists.MapGet("/{listId:guid}/sharing", HandleAsync)
      .WithName("GetShoppingListSharing")
      .Produces(StatusCodes.Status401Unauthorized)
      .Produces(StatusCodes.Status403Forbidden)
      .ProducesProblem(StatusCodes.Status404NotFound)
      .ProducesProblem(StatusCodes.Status500InternalServerError);
  }

  /// <summary>Get the sharing details of a shopping list.</summary>
  /// <remarks>Only a current owner can read the roster and outgoing invitation statuses.</remarks>
  /// <param name="listId">ID of the shopping list.</param>
  /// <param name="context">Authenticated request context.</param>
  /// <param name="handler">Shopping list sharing query handler.</param>
  /// <param name="cancellationToken">Request cancellation token.</param>
  /// <response code="200">The owner roster and outgoing invitation statuses.</response>
  /// <response code="401">No valid authentication credential was provided.</response>
  /// <response code="403">The Shopper or CatalogAdmin role is required.</response>
  /// <response code="404">The shopping list is unavailable to the caller.</response>
  /// <response code="500">The operation failed unexpectedly.</response>
  internal static async Task<Ok<SharingResponse>> HandleAsync(
    Guid listId,
    HttpContext context,
    Handler handler,
    CancellationToken cancellationToken
  ) {
    var query = new Query(new AuthenticatedShopper(context.User).Id, listId);

    ListSharing sharing = await handler.Handle(query, cancellationToken);

    return TypedResults.Ok(new SharingResponse(
      [.. sharing.Owners.Select(MapShopper)],
      [.. sharing.Invitations.Select(invite => new OutgoingResponse(
        invite.Id,
        MapShopper(invite.Recipient),
        invite.Status.ToString()))
      ]));
  }

  private static SharingShopper MapShopper(
    Application.Abstractions.Shopping.SharingShopper shopper
  ) => new(shopper.Username, shopper.DisplayName);

  internal sealed record SharingShopper(string Username, string DisplayName);
  internal sealed record SharingResponse(
    IReadOnlyList<SharingShopper> Owners,
    IReadOnlyList<OutgoingResponse> Invitations);
  internal sealed record OutgoingResponse(
    Guid Id, SharingShopper Recipient, string Status);
}