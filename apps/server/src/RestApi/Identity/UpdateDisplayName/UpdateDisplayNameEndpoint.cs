using System.ComponentModel.DataAnnotations;
using Metaspesa.Application.Identity;
using Metaspesa.RestApi.Security;

namespace Metaspesa.RestApi.Identity.UpdateDisplayName;

internal static class UpdateDisplayNameEndpoint {
  public static void MapUpdateDisplayNameEndpoint(this IEndpointRouteBuilder endpoints) {
    endpoints.MapPatch("/profile", UpdateAsync)
      .WithName("UpdateShopperDisplayName")
      .Produces(StatusCodes.Status204NoContent)
      .ProducesProblem(StatusCodes.Status400BadRequest)
      .Produces(StatusCodes.Status401Unauthorized)
      .ProducesProblem(StatusCodes.Status403Forbidden)
      .AddEndpointFilter<SessionCookieOriginFilter>()
      .RequireAuthorization();
  }

  /// <summary>Change the display name of the signed-in Shopper.</summary>
  /// <remarks>The update applies to the signed-in account.</remarks>
  /// <param name="request">The requested display name.</param>
  /// <param name="context">Authenticated request context.</param>
  /// <param name="handler">Display name update command handler.</param>
  /// <param name="cancellationToken">Request cancellation token.</param>
  /// <response code="204">The display name was saved.</response>
  /// <response code="400">The request or display name is invalid.</response>
  /// <response code="401">No valid authenticated Shopper was found.</response>
  /// <response code="403">The browser origin is disallowed.</response>
  internal static async Task<IResult> UpdateAsync(
    UpdateDisplayNameRequest request, HttpContext context,
    UpdateUserDisplayName.Handler handler, CancellationToken cancellationToken
  ) {
    var shopper = new AuthenticatedShopper(context.User);
    await handler.Handle(new UpdateUserDisplayName.Command(
      shopper.Id, request.DisplayName), cancellationToken);
    return Results.NoContent();
  }
}

internal sealed record UpdateDisplayNameRequest(
  [property: MaxLength(255)] string DisplayName);