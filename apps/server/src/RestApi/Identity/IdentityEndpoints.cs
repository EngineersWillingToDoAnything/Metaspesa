using Metaspesa.RestApi.Identity.CreateSession;
using Metaspesa.RestApi.Identity.CreateToken;
using Metaspesa.RestApi.Identity.DeleteSession;
using Metaspesa.RestApi.Identity.GetProfile;
using Metaspesa.RestApi.Identity.Register;
using Metaspesa.RestApi.Identity.UpdateDisplayName;

namespace Metaspesa.RestApi.Identity;

internal static class IdentityEndpoints {
  public static IEndpointRouteBuilder MapIdentityEndpoints(
    this IEndpointRouteBuilder endpoints
  ) {
    RouteGroupBuilder auth = endpoints.MapGroup("/api/v1/auth")
      .WithTags("Identity");

    auth.MapRegisterEndpoint();
    auth.MapCreateSessionEndpoint();
    auth.MapCreateTokenEndpoint();
    auth.MapDeleteSessionEndpoint();
    auth.MapGetProfileEndpoint();
    auth.MapUpdateDisplayNameEndpoint();

    return endpoints;
  }
}