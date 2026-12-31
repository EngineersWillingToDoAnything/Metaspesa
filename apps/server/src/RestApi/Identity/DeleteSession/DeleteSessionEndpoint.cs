using Metaspesa.RestApi.Security;

namespace Metaspesa.RestApi.Identity.DeleteSession;

internal static class DeleteSessionEndpoint {
  public static void MapDeleteSessionEndpoint(this IEndpointRouteBuilder endpoints) {
    endpoints.MapDelete("/sessions/current", Delete)
      .WithName("DeleteBrowserSession")
      .WithSummary("Sign out of the current browser.")
      .Produces(StatusCodes.Status204NoContent)
      .ProducesProblem(StatusCodes.Status403Forbidden)
      .AddEndpointFilter<AllowedOriginFilter>();
  }

  private static IResult Delete(HttpContext context, BrowserSessionCookie sessionCookie) {
    sessionCookie.Expire(context.Response.Cookies);
    return Results.NoContent();
  }
}