using Metaspesa.Application.Abstractions.Users;
using Metaspesa.Infrastructure;
using Microsoft.Extensions.Options;

namespace Metaspesa.RestApi.Identity;

internal sealed class BrowserSessionCookie(
  IOptions<SessionCookieOptions> settings
) {
  public void Set(IResponseCookies cookies, Token token) {
    cookies.Append(settings.Value.CookieName, token.Value, CreateOptions(token.ExpiresAt));
  }

  public void Expire(IResponseCookies cookies) {
    cookies.Delete(settings.Value.CookieName, CreateOptions());
  }

  private static CookieOptions CreateOptions(DateTimeOffset? expires = null) => new() {
    Expires = expires,
    HttpOnly = true,
    Path = "/",
    SameSite = SameSiteMode.Lax,
    Secure = true,
  };
}