using Metaspesa.Application.Abstractions.Users;
using Metaspesa.Application.Identity;
using Metaspesa.RestApi.Security;

namespace Metaspesa.RestApi.Identity.GetProfile;

internal static class GetProfileEndpoint {
  public static void MapGetProfileEndpoint(this IEndpointRouteBuilder endpoints) {
    endpoints.MapGet("/profile", ReadAsync)
      .WithName("GetShopperProfile")
      .WithSummary("Get the profile of the signed-in Shopper.")
      .Produces<ShopperProfile>()
      .Produces(StatusCodes.Status401Unauthorized)
      .RequireAuthorization();
  }

  private static async Task<IResult> ReadAsync(
    HttpContext context, GetShopperProfile.Handler handler, CancellationToken cancellationToken
  ) {
    context.Response.Headers.CacheControl = "no-store";
    var shopper = new AuthenticatedShopper(context.User);
    ShopperProfile? profile = await handler.Handle(
      new GetShopperProfile.Query(shopper.Id), cancellationToken);
    return profile is null ? Results.Unauthorized() : Results.Ok(profile);
  }
}