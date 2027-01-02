using Metaspesa.RestApi.Security;
using Microsoft.AspNetCore.Http.HttpResults;
using static Metaspesa.Application.Shopping.AcceptShoppingInvitation;

namespace Metaspesa.RestApi.Shopping.AcceptShoppingInvitation;

internal static class AcceptShoppingInvitationEndpoint {
  public static void MapAcceptShoppingInvitationEndpoint(this RouteGroupBuilder inbox) {
    inbox.MapPost("/{invitationId:guid}/accept", HandleAsync)
      .WithName("AcceptShoppingInvitation")
      .Produces(StatusCodes.Status202Accepted)
      .ProducesProblem(StatusCodes.Status400BadRequest)
      .Produces(StatusCodes.Status401Unauthorized)
      .ProducesProblem(StatusCodes.Status403Forbidden)
      .ProducesProblem(StatusCodes.Status404NotFound)
      .ProducesProblem(StatusCodes.Status409Conflict)
      .ProducesProblem(StatusCodes.Status500InternalServerError)
      .AddEndpointFilter<AllowedOriginFilter>();
  }

  /// <summary>Accept a shopping list invitation.</summary>
  /// <remarks>Only the addressed Shopper can accept. Ownership and the other pending invitations are updated in the background.</remarks>
  /// <param name="invitationId">ID of the shopping list invitation.</param>
  /// <param name="context">Authenticated request context.</param>
  /// <param name="handler">Accept shopping invitation command handler.</param>
  /// <param name="cancellationToken">Request cancellation token.</param>
  /// <response code="202">The invitation was accepted and the ownership update was queued.</response>
  /// <response code="400">The invitation ID is invalid.</response>
  /// <response code="401">No valid authentication credential was provided.</response>
  /// <response code="403">The browser origin is disallowed or the required role is missing.</response>
  /// <response code="404">The invitation is unavailable to the caller.</response>
  /// <response code="409">The invitation has expired or was already resolved.</response>
  /// <response code="500">The operation failed unexpectedly.</response>
  internal static async Task<StatusCodeHttpResult> HandleAsync(
    Guid invitationId,
    HttpContext context,
    Handler handler,
    CancellationToken cancellationToken
  ) {
    var command = new Command(
      new AuthenticatedShopper(context.User).Id, invitationId);
    await handler.Handle(command, cancellationToken);
    return TypedResults.StatusCode(StatusCodes.Status202Accepted);
  }
}