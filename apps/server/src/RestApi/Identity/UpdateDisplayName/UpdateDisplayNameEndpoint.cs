using System.ComponentModel.DataAnnotations;
using Metaspesa.Application.Identity;
using Metaspesa.RestApi.Security;

namespace Metaspesa.RestApi.Identity.UpdateDisplayName;

internal static class UpdateDisplayNameEndpoint {
  public static void MapUpdateDisplayNameEndpoint(this IEndpointRouteBuilder endpoints) {
    endpoints.MapPatch("/profile", UpdateAsync)
      .WithName("UpdateShopperDisplayName")
      .WithSummary("Change the display name of the signed-in Shopper.")
      .Produces(StatusCodes.Status204NoContent)
      .ProducesProblem(StatusCodes.Status400BadRequest)
      .Produces(StatusCodes.Status401Unauthorized)
      .ProducesProblem(StatusCodes.Status403Forbidden)
      .AddEndpointFilter<SessionCookieOriginFilter>()
      .RequireAuthorization();
  }

  private static async Task<IResult> UpdateAsync(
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