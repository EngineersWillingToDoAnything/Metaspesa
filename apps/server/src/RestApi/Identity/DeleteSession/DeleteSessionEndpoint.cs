using Metaspesa.RestApi.Security;

namespace Metaspesa.RestApi.Identity.DeleteSession;

internal static class DeleteSessionEndpoint {
  public static void MapDeleteSessionEndpoint(this IEndpointRouteBuilder endpoints) {
    endpoints.MapDelete("/sessions/current", Delete)
      .WithName("DeleteBrowserSession")
      .Produces(StatusCodes.Status204NoContent)
      .ProducesProblem(StatusCodes.Status403Forbidden)
      .AddEndpointFilter<AllowedOriginFilter>();
  }

  /// <summary>Sign out of the current browser.</summary>
  /// <remarks>Expires the browser session cookie. The endpoint can also clear an expired session.</remarks>
  /// <param name="context">Current HTTP context.</param>
  /// <param name="sessionCookie">Browser session cookie service.</param>
  /// <response code="204">The browser session cookie was expired.</response>
  /// <response code="403">The browser origin is disallowed.</response>
  internal static IResult Delete(HttpContext context, BrowserSessionCookie sessionCookie) {
    sessionCookie.Expire(context.Response.Cookies);
    return Results.NoContent();
  }
}