using Metaspesa.RestApi.Security;
using Microsoft.AspNetCore.Http.HttpResults;
using static Metaspesa.Application.Shopping.InviteShopper;

namespace Metaspesa.RestApi.Shopping.InviteShopper;

internal static class InviteShopperEndpoint {
  public static void MapInviteShopperEndpoint(this RouteGroupBuilder lists) {
    lists.MapPost("/{listId:guid}/invitations", HandleAsync)
      .WithName("InviteShopper")
      .Produces(StatusCodes.Status202Accepted)
      .ProducesProblem(StatusCodes.Status400BadRequest)
      .Produces(StatusCodes.Status401Unauthorized)
      .ProducesProblem(StatusCodes.Status403Forbidden)
      .ProducesProblem(StatusCodes.Status404NotFound)
      .ProducesProblem(StatusCodes.Status409Conflict)
      .ProducesProblem(StatusCodes.Status500InternalServerError)
      .AddEndpointFilter<AllowedOriginFilter>();
  }

  /// <summary>Invite a Shopper to co-own a shopping list.</summary>
  /// <remarks>Only a current owner can invite a Shopper by username. The invitation is created in the background and expires one day after the request.</remarks>
  /// <param name="listId">ID of the shopping list.</param>
  /// <param name="body">The recipient username, with an optional @ prefix.</param>
  /// <param name="context">Authenticated request context.</param>
  /// <param name="handler">Invite Shopper command handler.</param>
  /// <param name="cancellationToken">Request cancellation token.</param>
  /// <response code="202">The request to create the invitation was queued.</response>
  /// <response code="400">The request body or username is invalid.</response>
  /// <response code="401">No valid authentication credential was provided.</response>
  /// <response code="403">The browser origin is disallowed or the required role is missing.</response>
  /// <response code="404">The list is unavailable to the caller or the username was not found.</response>
  /// <response code="409">The recipient already owns the shopping list.</response>
  /// <response code="500">The operation failed unexpectedly.</response>
  internal static async Task<StatusCodeHttpResult> HandleAsync(
    Guid listId,
    InviteRequest body,
    HttpContext context,
    Handler handler,
    CancellationToken cancellationToken
  ) {
    var command = new Command(
      new AuthenticatedShopper(context.User).Id, listId, body.Username);
    await handler.Handle(command, cancellationToken);
    return TypedResults.StatusCode(StatusCodes.Status202Accepted);
  }

  internal sealed record InviteRequest(string Username);
}