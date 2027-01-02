using System.ComponentModel.DataAnnotations;
using Metaspesa.RestApi.Security;
using Microsoft.AspNetCore.Http.HttpResults;
using static Metaspesa.Application.Shopping.MarkShoppingInvitationsSeen;

namespace Metaspesa.RestApi.Shopping.MarkShoppingInvitationsSeen;

internal static class MarkShoppingInvitationsSeenEndpoint {
  public static void MapMarkShoppingInvitationsSeenEndpoint(this RouteGroupBuilder inbox) {
    inbox.MapPost("/seen", HandleAsync)
      .WithName("MarkShoppingInvitationsSeen")
      .ProducesProblem(StatusCodes.Status400BadRequest)
      .Produces(StatusCodes.Status401Unauthorized)
      .ProducesProblem(StatusCodes.Status403Forbidden)
      .ProducesProblem(StatusCodes.Status404NotFound)
      .ProducesProblem(StatusCodes.Status500InternalServerError)
      .AddEndpointFilter<AllowedOriginFilter>();
  }

  /// <summary>Mark rendered shopping list invitations as seen.</summary>
  /// <remarks>All supplied IDs must identify invitations addressed to the caller. A missing or foreign ID rejects the entire request. Invitations already seen or resolved can be submitted again. Marking an invitation as seen does not change its status.</remarks>
  /// <param name="body">IDs of the invitations rendered to the caller.</param>
  /// <param name="context">Authenticated request context.</param>
  /// <param name="handler">Mark invitations seen command handler.</param>
  /// <param name="cancellationToken">Request cancellation token.</param>
  /// <response code="204">The supplied invitations were marked as seen.</response>
  /// <response code="400">The request body is invalid.</response>
  /// <response code="401">No valid authentication credential was provided.</response>
  /// <response code="403">The browser origin is disallowed or the required role is missing.</response>
  /// <response code="404">At least one supplied invitation is unavailable to the caller.</response>
  /// <response code="500">The operation failed unexpectedly.</response>
  internal static async Task<NoContent> HandleAsync(
    SeenRequest body,
    HttpContext context,
    Handler handler,
    CancellationToken cancellationToken
  ) {
    var command = new Command(
      new AuthenticatedShopper(context.User).Id, body.InvitationIds);
    await handler.Handle(command, cancellationToken);
    return TypedResults.NoContent();
  }

  internal sealed record SeenRequest(
    [property: Required] IReadOnlyList<Guid> InvitationIds);
}