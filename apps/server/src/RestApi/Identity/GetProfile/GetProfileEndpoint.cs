using Metaspesa.Application.Abstractions.Users;
using Metaspesa.Application.Identity;
using Metaspesa.RestApi.Security;

namespace Metaspesa.RestApi.Identity.GetProfile;

internal static class GetProfileEndpoint {
  public static void MapGetProfileEndpoint(this IEndpointRouteBuilder endpoints) {
    endpoints.MapGet("/profile", ReadAsync)
      .WithName("GetShopperProfile")
      .Produces<ShopperProfile>()
      .Produces(StatusCodes.Status401Unauthorized)
      .RequireAuthorization();
  }

  /// <summary>Get the profile of the signed-in Shopper.</summary>
  /// <remarks>The response is private and is not cached.</remarks>
  /// <param name="context">Authenticated request context.</param>
  /// <param name="handler">Shopper profile query handler.</param>
  /// <param name="cancellationToken">Request cancellation token.</param>
  /// <response code="200">The current Shopper profile.</response>
  /// <response code="401">No valid authenticated Shopper profile was found.</response>
  internal static async Task<IResult> ReadAsync(
    HttpContext context, GetShopperProfile.Handler handler, CancellationToken cancellationToken
  ) {
    context.Response.Headers.CacheControl = "no-store";
    var shopper = new AuthenticatedShopper(context.User);
    ShopperProfile? profile = await handler.Handle(
      new GetShopperProfile.Query(shopper.Id), cancellationToken);
    return profile is null ? Results.Unauthorized() : Results.Ok(profile);
  }
}