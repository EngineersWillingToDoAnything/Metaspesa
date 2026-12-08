using System.Net;
using Metaspesa.Infrastructure.Scraping;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Metaspesa.Infrastructure.UnitTests.Scraping;

public sealed class ScraperAuthenticationHandlerTests {
  private readonly ISecretVault _vault = Substitute.For<ISecretVault>();

  public ScraperAuthenticationHandlerTests() {
    _vault.ReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
      .Returns((string?)null);
  }

  [Fact]
  public async Task SendAsync_UsesConfiguredTokenWhenSecretIsMissing() {
    // Arrange
    string? authorization = null;
    using var inner = new StubHttpHandler(
      request => authorization = request.Headers.Authorization?.ToString()
    );
    using ScraperAuthenticationHandler authentication = CreateHandler(inner);
    using var invoker = new HttpMessageInvoker(authentication, disposeHandler: false);
    using var request = new HttpRequestMessage(HttpMethod.Get, "http://scraper/categories");

    // Act
    using HttpResponseMessage response = await invoker.SendAsync(
      request, TestContext.Current.CancellationToken);

    // Assert
    Assert.Equal("Bearer configured-token", authorization);
  }

  [Fact]
  public async Task SendAsync_PrefersVaultSecretOverConfiguredToken() {
    // Arrange
    _vault.ReadAsync("scraper_api_token", Arg.Any<CancellationToken>()).Returns("vault-token");
    string? authorization = null;
    using var inner = new StubHttpHandler(
      request => authorization = request.Headers.Authorization?.ToString());
    using ScraperAuthenticationHandler authentication = CreateHandler(inner);
    using var invoker = new HttpMessageInvoker(authentication, disposeHandler: false);
    using var request = new HttpRequestMessage(HttpMethod.Get, "http://scraper/categories");

    // Act
    using HttpResponseMessage response = await invoker.SendAsync(
      request, TestContext.Current.CancellationToken);

    // Assert
    Assert.Equal("Bearer vault-token", authorization);
  }

  [Theory]
  [InlineData(null)]
  [InlineData(" ")]
  public async Task SendAsync_RejectsMissingCredentialsBeforeSending(
    string? token
  ) {
    // Arrange
    using var inner = new StubHttpHandler(
      _ => Assert.Fail("Unauthenticated request must not be sent"));
    using ScraperAuthenticationHandler authentication = CreateHandler(inner, token);
    using var invoker = new HttpMessageInvoker(authentication, disposeHandler: false);
    using var request = new HttpRequestMessage(HttpMethod.Get, "http://scraper/categories");

    // Act
    async Task action() {
      using HttpResponseMessage response = await invoker.SendAsync(
        request, TestContext.Current.CancellationToken);
    }

    // Assert
    await Assert.ThrowsAsync<InvalidOperationException>(action);

  }

  [Theory]
  [InlineData("")]
  [InlineData(" ")]
  public async Task SendAsync_RejectsEmptyVaultSecretEvenWhenFallbackExists(
    string secret
  ) {
    // Arrange
    _vault.ReadAsync("scraper_api_token", Arg.Any<CancellationToken>())
      .Returns(secret);
    using var inner = new StubHttpHandler(
      _ => Assert.Fail("Empty vault secret must disable access"));
    using ScraperAuthenticationHandler authentication = CreateHandler(inner);
    using var invoker = new HttpMessageInvoker(authentication, disposeHandler: false);
    using var request = new HttpRequestMessage(HttpMethod.Get, "http://scraper/categories");

    // Act
    async Task action() {
      using HttpResponseMessage response = await invoker.SendAsync(
        request, TestContext.Current.CancellationToken);
    }

    // Assert
    await Assert.ThrowsAsync<InvalidOperationException>(action);
  }

  [Fact]
  public async Task SendAsync_ReadsCurrentTokenForEachRequest() {
    // Arrange
    _vault.ReadAsync("scraper_api_token", Arg.Any<CancellationToken>())
      .Returns("first", "second");
    var authorizations = new List<string?>();
    using var inner = new StubHttpHandler(
      request => authorizations.Add(request.Headers.Authorization?.ToString()));
    using ScraperAuthenticationHandler authentication = CreateHandler(inner);
    using var invoker = new HttpMessageInvoker(authentication, disposeHandler: false);
    using var categories = new HttpRequestMessage(
      HttpMethod.Get, "http://scraper/categories");
    using var products = new HttpRequestMessage(
      HttpMethod.Get, "http://scraper/categories/dairy/products");

    // Act
    using HttpResponseMessage first = await invoker.SendAsync(
      categories, TestContext.Current.CancellationToken);
    using HttpResponseMessage second = await invoker.SendAsync(
      products, TestContext.Current.CancellationToken);

    // Assert
    Assert.Equal(["Bearer first", "Bearer second"], authorizations);
  }

  private ScraperAuthenticationHandler CreateHandler(
    HttpMessageHandler inner, string? token = "configured-token"
  ) {
    IOptions<ScraperApiOptions> options = Options.Create(
      new ScraperApiOptions { Token = token });
    return new ScraperAuthenticationHandler(_vault, options) {
      InnerHandler = inner,
    };
  }

  private sealed class StubHttpHandler(
    Action<HttpRequestMessage> inspect
  ) : HttpMessageHandler {
    protected override Task<HttpResponseMessage> SendAsync(
      HttpRequestMessage request, CancellationToken cancellationToken
    ) {
      inspect(request);
      return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
    }
  }
}