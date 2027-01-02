using Metaspesa.RestApi.Security;
using Microsoft.AspNetCore.Http.HttpResults;
using static Metaspesa.Application.Shopping.GetShoppingInvitations;
using IncomingInvitationReadModel = Metaspesa.Application.Abstractions.Shopping.IncomingInvitation;

namespace Metaspesa.RestApi.Shopping.GetShoppingInvitations;

internal static class GetShoppingInvitationsEndpoint {
  public static void MapGetShoppingInvitationsEndpoint(
    this RouteGroupBuilder inbox
  ) {
    inbox.MapGet("", HandleAsync)
      .WithName("GetShoppingInvitations")
      .Produces(StatusCodes.Status401Unauthorized)
      .Produces(StatusCodes.Status403Forbidden)
      .ProducesProblem(StatusCodes.Status500InternalServerError);
  }

  /// <summary>Get the signed-in Shopper's pending invitations.</summary>
  /// <remarks>Returns active invitations addressed to the caller and their seen state. Reading the inbox does not mark invitations as seen.</remarks>
  /// <param name="context">Authenticated request context.</param>
  /// <param name="handler">Invitations inbox query handler.</param>
  /// <param name="cancellationToken">Request cancellation token.</param>
  /// <response code="200">The caller's pending invitations.</response>
  /// <response code="401">No valid authentication credential was provided.</response>
  /// <response code="403">The Shopper or CatalogAdmin role is required.</response>
  /// <response code="500">The operation failed unexpectedly.</response>
  internal static async Task<Ok<IncomingInvitation[]>> HandleAsync(
    HttpContext context, Handler handler, CancellationToken cancellationToken
  ) {
    var query = new Query(new AuthenticatedShopper(context.User).Id);

    IReadOnlyList<IncomingInvitationReadModel> invitations = await handler
      .Handle(query, cancellationToken);

    return TypedResults.Ok(invitations
      .Select(invite => new IncomingInvitation(
        invite.Id,
        invite.ListId,
        invite.ListName,
        invite.SenderUsername,
        invite.Seen))
      .ToArray());
  }

  internal sealed record IncomingInvitation(
    Guid Id, Guid ListId, string ListName, string SenderUsername, bool Seen);
}