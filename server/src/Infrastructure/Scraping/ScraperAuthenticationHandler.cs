using System.Net.Http.Headers;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;

namespace Metaspesa.Infrastructure.Scraping;

internal sealed class ScraperAuthenticationHandler(
  ISecretVault secretVault, IOptions<ScraperApiOptions> options
) : DelegatingHandler {
  protected override async Task<HttpResponseMessage> SendAsync(
    HttpRequestMessage request, CancellationToken cancellationToken
  ) {
    ScraperApiOptions settings = options.Value;
    string? token = await secretVault.ReadAsync(settings.TokenSecretName, cancellationToken)
      ?? settings.Token;
    if (string.IsNullOrWhiteSpace(token)) {
      throw new InvalidOperationException("Scraper API token is not configured.");
    }

    request.Headers.Authorization = new AuthenticationHeaderValue(
      JwtBearerDefaults.AuthenticationScheme, token);
    return await base.SendAsync(request, cancellationToken);
  }
}