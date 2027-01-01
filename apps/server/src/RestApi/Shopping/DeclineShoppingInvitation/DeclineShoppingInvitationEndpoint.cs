using Metaspesa.RestApi.Security;
using Microsoft.AspNetCore.Http.HttpResults;
using static Metaspesa.Application.Shopping.DeclineShoppingInvitation;

namespace Metaspesa.RestApi.Shopping.DeclineShoppingInvitation;

internal static class DeclineShoppingInvitationEndpoint {
  public static void MapDeclineShoppingInvitationEndpoint(this RouteGroupBuilder inbox) {
    inbox.MapPost("/{invitationId:guid}/decline", HandleAsync)
      .WithName("DeclineShoppingInvitation")
      .Produces(StatusCodes.Status204NoContent)
      .ProducesProblem(StatusCodes.Status400BadRequest)
      .Produces(StatusCodes.Status401Unauthorized)
      .ProducesProblem(StatusCodes.Status403Forbidden)
      .ProducesProblem(StatusCodes.Status404NotFound)
      .ProducesProblem(StatusCodes.Status409Conflict)
      .ProducesProblem(StatusCodes.Status500InternalServerError)
      .AddEndpointFilter<AllowedOriginFilter>();
  }

  /// <summary>Decline a shopping list invitation.</summary>
  /// <remarks>Only the addressed Shopper can decline. Declining resolves the selected invitation.</remarks>
  /// <param name="invitationId">ID of the shopping list invitation.</param>
  /// <param name="context">Authenticated request context.</param>
  /// <param name="handler">Decline shopping invitation command handler.</param>
  /// <param name="cancellationToken">Request cancellation token.</param>
  /// <response code="204">The invitation was declined.</response>
  /// <response code="400">The invitation ID is invalid.</response>
  /// <response code="401">No valid authentication credential was provided.</response>
  /// <response code="403">The browser origin is disallowed or the required role is missing.</response>
  /// <response code="404">The invitation is unavailable to the caller.</response>
  /// <response code="409">The invitation has expired or was already resolved.</response>
  /// <response code="500">The operation failed unexpectedly.</response>
  internal static async Task<NoContent> HandleAsync(
    Guid invitationId,
    HttpContext context,
    Handler handler,
    CancellationToken cancellationToken
  ) {
    var command = new Command(new AuthenticatedShopper(context.User).Id, invitationId);
    await handler.Handle(command, cancellationToken);
    return TypedResults.NoContent();
  }
}