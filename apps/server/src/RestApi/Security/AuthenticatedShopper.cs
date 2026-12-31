using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace Metaspesa.RestApi.Security;

internal sealed class AuthenticatedShopper(ClaimsPrincipal principal) {
  public Guid Id =>
    Guid.TryParse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub) ??
      principal.FindFirstValue(ClaimTypes.NameIdentifier), out Guid id)
      ? id : throw new UnauthorizedAccessException("Missing user ID claim.");
}