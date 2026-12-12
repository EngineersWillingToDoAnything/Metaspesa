using System.Net;
using System.Net.Mime;
using System.Text;
using System.Text.Json;
using Metaspesa.Application.Abstractions.Markets;
using Metaspesa.Infrastructure.Scraping;
using Metaspesa.Infrastructure.Scraping.Generated;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;
using Microsoft.Kiota.Abstractions;
using Microsoft.Kiota.Abstractions.Authentication;
using Microsoft.Kiota.Http.HttpClientLibrary;
using NSubstitute;
using CategoriesProblem = Metaspesa.Infrastructure.Scraping.Generated.Api.V1.Markets.Item.Categories.Categories4XXError;

namespace Metaspesa.Infrastructure.UnitTests.Scraping;

public sealed class HttpMarketScraperTests {
  private const string MarketName = "Alcampo";
  private const string PostalCode = "38320";

  [Fact]
  public async Task GetCategoriesAsync_PreservesLabels() {
    // Arrange
    using var handler = new StubHttpHandler(
      """["Lácteos","Fruta / Verdura"]""");
    using HttpClient httpClient = CreateHttpClient(handler);
    using HttpClientRequestAdapter adapter = CreateAdapter(httpClient);
    var scraper = new HttpMarketScraper(new ScraperApiClient(adapter));

    // Act
    IReadOnlyCollection<string> categories = await scraper.GetCategoriesAsync(
      MarketName, PostalCode, TestContext.Current.CancellationToken);

    // Assert
    Assert.Equal(["Lácteos", "Fruta / Verdura"], categories);
  }

  [Fact]
  public async Task GetCategoriesAsync_EncodesParameters() {
    // Arrange
    Uri? requestedUri = null;
    HttpMethod? method = null;
    using var handler = new StubHttpHandler((request, _) => {
      requestedUri = request.RequestUri;
      method = request.Method;
      return Task.FromResult(JsonResponse("[]"));
    });
    using HttpClient httpClient = CreateHttpClient(handler);
    using HttpClientRequestAdapter adapter = CreateAdapter(httpClient);
    var scraper = new HttpMarketScraper(new ScraperApiClient(adapter));
    const string expectedUri = "http://scraper:8000/api/v1/markets/"
      + "Fruter%C3%ADa%20Manolo/categories?postal_code=38%20%26%2032";

    // Act
    await scraper.GetCategoriesAsync(
      "Frutería Manolo", "38 & 32", TestContext.Current.CancellationToken);

    // Assert
    Assert.Equal(
      (expectedUri, HttpMethod.Get),
      (requestedUri?.AbsoluteUri, method));
  }

  [Fact]
  public async Task GetCategoryProductsAsync_PreservesRawValues() {
    // Arrange
    const string json = """
      [{
        "name":"  Leche  ",
        "price_text":"1,25 €",
        "category":"Lácteos",
        "subcategory":"Leche",
        "image_url":"unprocessed image",
        "quantity_text":"6 x 1 L"
      }]
      """;
    using var handler = new StubHttpHandler(json);
    using HttpClient httpClient = CreateHttpClient(handler);
    using HttpClientRequestAdapter adapter = CreateAdapter(httpClient);
    var scraper = new HttpMarketScraper(new ScraperApiClient(adapter));
    var expected = new RawProductObservation(
      "  Leche  ", "1,25 €", "Lácteos", "Leche",
      "unprocessed image", "6 x 1 L");

    // Act
    IReadOnlyCollection<RawProductObservation> products =
      await scraper.GetCategoryProductsAsync(
        MarketName, "Lácteos", PostalCode,
        TestContext.Current.CancellationToken);

    // Assert
    Assert.Equal([expected], products);
  }

  [Fact]
  public async Task GetCategoryProductsAsync_EncodesCategory() {
    // Arrange
    Uri? requestedUri = null;
    using var handler = new StubHttpHandler((request, _) => {
      requestedUri = request.RequestUri;
      return Task.FromResult(JsonResponse("[]"));
    });
    using HttpClient httpClient = CreateHttpClient(handler);
    using HttpClientRequestAdapter adapter = CreateAdapter(httpClient);
    var scraper = new HttpMarketScraper(new ScraperApiClient(adapter));
    const string expectedUri = "http://scraper:8000/api/v1/markets/Alcampo/"
      + "categories/L%C3%A1cteos%20%26%20huevos/products?postal_code=38320";

    // Act
    await scraper.GetCategoryProductsAsync(
      MarketName, "Lácteos & huevos", PostalCode,
      TestContext.Current.CancellationToken);

    // Assert
    Assert.Equal(expectedUri, requestedUri?.AbsoluteUri);
  }

  [Fact]
  public async Task GetCategoryProductsAsync_AllowsMissingQuantity() {
    // Arrange
    const string json = """
      [{
        "name":"Leche",
        "price_text":"1.25",
        "category":"Lácteos",
        "subcategory":"Leche",
        "image_url":"image"
      }]
      """;
    using var handler = new StubHttpHandler(json);
    using HttpClient httpClient = CreateHttpClient(handler);
    using HttpClientRequestAdapter adapter = CreateAdapter(httpClient);
    var scraper = new HttpMarketScraper(new ScraperApiClient(adapter));
    var expected = new RawProductObservation(
      "Leche", "1.25", "Lácteos", "Leche", "image", null);

    // Act
    IReadOnlyCollection<RawProductObservation> products =
      await scraper.GetCategoryProductsAsync(
        MarketName, "Lácteos", PostalCode,
        TestContext.Current.CancellationToken);

    // Assert
    Assert.Equal([expected], products);
  }

  [Fact]
  public async Task GetCategoryProductsAsync_ReturnsEmptyCategory() {
    // Arrange
    using var handler = new StubHttpHandler("[]");
    using HttpClient httpClient = CreateHttpClient(handler);
    using HttpClientRequestAdapter adapter = CreateAdapter(httpClient);
    var scraper = new HttpMarketScraper(new ScraperApiClient(adapter));

    // Act
    IReadOnlyCollection<RawProductObservation> products =
      await scraper.GetCategoryProductsAsync(
        MarketName, "Lácteos", PostalCode,
        TestContext.Current.CancellationToken);

    // Assert
    Assert.Empty(products);
  }

  [Theory]
  [InlineData("1", 1, 20)]
  [InlineData("3", 3, 80)]
  public async Task DependencyInjection_RetriesServiceUnavailableWithinConfiguredLimits(
    string maxAttempts, int expectedAttempts, int expectedTotalSeconds
  ) {
    // Arrange
    IConfiguration configuration = new ConfigurationBuilder()
      .AddInMemoryCollection(new Dictionary<string, string?> {
        ["ScraperApi:TimeoutSeconds"] = "20",
        ["ScraperApi:MaxAttempts"] = maxAttempts,
      })
      .Build();
    using var handler = new StubHttpHandler((_, _) => Task.FromResult(
      JsonResponse("{}", HttpStatusCode.ServiceUnavailable)));
    var services = new ServiceCollection();
    services.AddLogging();
    services.AddSingleton(configuration);
    services.AddInfrastructure();
    ISecretVault vault = Substitute.For<ISecretVault>();
    vault.ReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns("scraper-token");
    services.AddSingleton(vault);
    services.ConfigureHttpClientDefaults(builder =>
      builder.ConfigurePrimaryHttpMessageHandler(() => handler));
    var attemptTimeouts = new List<TimeSpan>();
    TimeSpan totalTimeout = TimeSpan.Zero;
    services.PostConfigureAll<HttpStandardResilienceOptions>(options => {
      options.Retry.DelayGenerator = static _ => ValueTask.FromResult<TimeSpan?>(TimeSpan.Zero);
      options.TotalRequestTimeout.TimeoutGenerator = _ => {
        totalTimeout = options.TotalRequestTimeout.Timeout;
        return ValueTask.FromResult(totalTimeout);
      };
      options.AttemptTimeout.TimeoutGenerator = _ => {
        attemptTimeouts.Add(options.AttemptTimeout.Timeout);
        return ValueTask.FromResult(options.AttemptTimeout.Timeout);
      };
    });
    await using ServiceProvider provider = services.BuildServiceProvider(validateScopes: true);
    using HttpClient client = provider.GetRequiredService<IHttpClientFactory>().CreateClient("ScraperApi");

    // Act
    using HttpResponseMessage response = await client.GetAsync(
      new Uri("api/v1/markets/Alcampo/categories", UriKind.Relative),
      TestContext.Current.CancellationToken);

    // Assert
    Assert.Equal(Enumerable.Repeat(TimeSpan.FromSeconds(20), expectedAttempts), attemptTimeouts);
    var expectedTotal = TimeSpan.FromSeconds(expectedTotalSeconds);
    Assert.Equal((expectedTotal, expectedTotal), (totalTimeout, client.Timeout));
  }

  [Theory]
  [InlineData("null")]
  [InlineData("{}")]
  [InlineData("invalid json")]
  [InlineData("[{}]")]
  [InlineData("[null]")]
  [InlineData("[42]")]
  [InlineData("""
    [{
      "name":null,
      "price_text":"1",
      "category":"Dairy",
      "subcategory":"Milk",
      "image_url":"image"
    }]
    """)]
  public async Task GetCategoryProductsAsync_RejectsBadPayload(string json) {
    // Arrange
    using var handler = new StubHttpHandler(json);
    using HttpClient httpClient = CreateHttpClient(handler);
    using HttpClientRequestAdapter adapter = CreateAdapter(httpClient);
    var scraper = new HttpMarketScraper(new ScraperApiClient(adapter));

    // Act
    Exception? error = await Record.ExceptionAsync(() =>
      scraper.GetCategoryProductsAsync(
        MarketName, "Lácteos", PostalCode,
        TestContext.Current.CancellationToken));

    // Assert
    Assert.True(error is JsonException or ApiException);
  }

  [Theory]
  [InlineData(HttpStatusCode.Unauthorized)]
  [InlineData(HttpStatusCode.NotFound)]
  [InlineData(HttpStatusCode.UnprocessableEntity)]
  [InlineData(HttpStatusCode.ServiceUnavailable)]
  public async Task GetCategoriesAsync_PropagatesFailureStatus(
    HttpStatusCode statusCode
  ) {
    // Arrange
    const string json = """{"detail":"Upstream failure"}""";
    using var handler = new StubHttpHandler((_, _) =>
      Task.FromResult(JsonResponse(
        json, statusCode, MediaTypeNames.Application.ProblemJson)));
    using HttpClient httpClient = CreateHttpClient(handler);
    using HttpClientRequestAdapter adapter = CreateAdapter(httpClient);
    var scraper = new HttpMarketScraper(new ScraperApiClient(adapter));

    // Act
    ApiException error = await Assert.ThrowsAnyAsync<ApiException>(() =>
      scraper.GetCategoriesAsync(
        MarketName, PostalCode, TestContext.Current.CancellationToken));

    // Assert
    Assert.Equal((int)statusCode, error.ResponseStatusCode);
  }

  [Fact]
  public async Task GetCategoriesAsync_PropagatesCancellation() {
    // Arrange
    using var cancellation = new CancellationTokenSource();
    using var handler = new StubHttpHandler(async (_, token) => {
      await cancellation.CancelAsync();
      token.ThrowIfCancellationRequested();
      return JsonResponse("[]");
    });
    using HttpClient httpClient = CreateHttpClient(handler);
    using HttpClientRequestAdapter adapter = CreateAdapter(httpClient);
    var scraper = new HttpMarketScraper(new ScraperApiClient(adapter));

    // Act / Assert
    await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
      scraper.GetCategoriesAsync(
        MarketName, PostalCode, cancellation.Token));
  }

  [Fact]
  public async Task DependencyInjection_UsesConfiguredClient() {
    // Arrange
    IConfiguration configuration = new ConfigurationBuilder()
      .AddInMemoryCollection(new Dictionary<string, string?> {
        ["ScraperApi:BaseAddress"] = "https://scraper.example:8443/",
        ["ScraperApi:Token"] = "configured-token",
      })
      .Build();
    Uri? requestedUri = null;
    string? token = null;
    using var handler = new StubHttpHandler((request, _) => {
      requestedUri = request.RequestUri;
      token = request.Headers.Authorization?.Parameter;
      return Task.FromResult(JsonResponse("[]"));
    });
    var services = new ServiceCollection();
    services.AddLogging();
    services.AddSingleton(configuration);
    services.AddInfrastructure();
    ISecretVault vault = Substitute.For<ISecretVault>();
    vault.ReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
      .Returns((string?)null);
    services.AddSingleton(vault);
    services.ConfigureHttpClientDefaults(builder =>
      builder.ConfigurePrimaryHttpMessageHandler(() => handler));
    await using ServiceProvider provider =
      services.BuildServiceProvider(validateScopes: true);
    await using AsyncServiceScope scope = provider.CreateAsyncScope();
    IMarketScraper scraper =
      scope.ServiceProvider.GetRequiredService<IMarketScraper>();
    const string expectedUri = "https://scraper.example:8443/api/v1/"
      + "markets/Alcampo/categories?postal_code=38320";

    // Act
    await scraper.GetCategoriesAsync(
      MarketName, PostalCode, TestContext.Current.CancellationToken);

    // Assert
    Assert.Equal(
      (expectedUri, "configured-token"),
      (requestedUri?.AbsoluteUri, token));
  }

  [Theory]
  [InlineData("null")]
  [InlineData("{}")]
  [InlineData("[null]")]
  [InlineData("[42]")]
  public async Task GetCategoriesAsync_RejectsInvalidArrays(string json) {
    // Arrange
    using var handler = new StubHttpHandler(json);
    using HttpClient httpClient = CreateHttpClient(handler);
    using HttpClientRequestAdapter adapter = CreateAdapter(httpClient);
    var scraper = new HttpMarketScraper(new ScraperApiClient(adapter));

    // Act
    Exception? error = await Record.ExceptionAsync(() =>
      scraper.GetCategoriesAsync(
        MarketName, PostalCode, TestContext.Current.CancellationToken));

    // Assert
    Assert.True(error is JsonException or ApiException);
  }

  [Fact]
  public async Task GetCategoriesAsync_PropagatesNetworkFailure() {
    // Arrange
    var failure = new HttpRequestException("Connection failed");
    using var handler = new StubHttpHandler((_, _) =>
      Task.FromException<HttpResponseMessage>(failure));
    using HttpClient httpClient = CreateHttpClient(handler);
    using HttpClientRequestAdapter adapter = CreateAdapter(httpClient);
    var scraper = new HttpMarketScraper(new ScraperApiClient(adapter));

    // Act
    HttpRequestException error =
      await Assert.ThrowsAsync<HttpRequestException>(() =>
        scraper.GetCategoriesAsync(
          MarketName, PostalCode, TestContext.Current.CancellationToken));

    // Assert
    Assert.Same(failure, error);
  }

  [Fact]
  public async Task GetCategoriesAsync_RejectsSimilarMediaType() {
    // Arrange
    string mediaType = MediaTypeNames.Application.ProblemJson + "-invalid";
    using var handler = new StubHttpHandler((_, _) =>
      Task.FromResult(JsonResponse("{}", mediaType: mediaType)));
    using HttpClient httpClient = CreateHttpClient(handler);
    using HttpClientRequestAdapter adapter = CreateAdapter(httpClient);
    var scraper = new HttpMarketScraper(new ScraperApiClient(adapter));

    // Act / Assert
    await Assert.ThrowsAnyAsync<ApiException>(() =>
      scraper.GetCategoriesAsync(
        MarketName, PostalCode, TestContext.Current.CancellationToken));
  }

  [Fact]
  public async Task GetCategoryProductsAsync_PreservesNullQuantity() {
    // Arrange
    const string json = """
      [{
        "name":"Leche",
        "price_text":"1.25",
        "category":"Lácteos",
        "subcategory":"Leche",
        "image_url":"image",
        "quantity_text":null
      }]
      """;
    using var handler = new StubHttpHandler(json);
    using HttpClient httpClient = CreateHttpClient(handler);
    using HttpClientRequestAdapter adapter = CreateAdapter(httpClient);
    var scraper = new HttpMarketScraper(new ScraperApiClient(adapter));

    // Act
    IReadOnlyCollection<RawProductObservation> products =
      await scraper.GetCategoryProductsAsync(
        MarketName, "Lácteos", PostalCode,
        TestContext.Current.CancellationToken);

    // Assert
    Assert.Null(Assert.Single(products).QuantityText);
  }

  [Fact]
  public async Task GetCategoriesAsync_PreservesProblemDetails() {
    // Arrange
    const string json = """
      {
        "type":"about:blank",
        "title":"Unprocessable Entity",
        "status":422,
        "detail":"Invalid postal code",
        "instance":"/categories",
        "errors":[{"detail":"Invalid value"}]
      }
      """;
    using var handler = new StubHttpHandler((_, _) =>
      Task.FromResult(JsonResponse(
        json, HttpStatusCode.UnprocessableEntity,
        MediaTypeNames.Application.ProblemJson)));
    using HttpClient httpClient = CreateHttpClient(handler);
    using HttpClientRequestAdapter adapter = CreateAdapter(httpClient);
    var scraper = new HttpMarketScraper(new ScraperApiClient(adapter));

    // Act
    CategoriesProblem problem =
      await Assert.ThrowsAsync<CategoriesProblem>(() =>
        scraper.GetCategoriesAsync(
          MarketName, PostalCode, TestContext.Current.CancellationToken));

    // Assert
    Assert.Equal(
      (422, "Invalid postal code", "/categories", true),
      (problem.ResponseStatusCode, problem.Detail, problem.Instance,
        problem.AdditionalData.ContainsKey("errors")));
  }

  [Theory]
  [InlineData("ScraperApi:BaseAddress", "ftp://scraper.example/")]
  [InlineData("ScraperApi:TokenSecretName", " ")]
  [InlineData("ScraperApi:TimeoutSeconds", "0")]
  [InlineData("ScraperApi:MaxAttempts", "0")]
  [InlineData("ScraperApi:MaxAttempts", "350")]
  public void DependencyInjection_RejectsInvalidConfiguration(
    string key, string value
  ) {
    // Arrange
    IConfiguration configuration = new ConfigurationBuilder()
      .AddInMemoryCollection(
        new Dictionary<string, string?> { [key] = value })
      .Build();
    var services = new ServiceCollection();
    services.AddLogging();
    services.AddSingleton(configuration);
    services.AddInfrastructure();
    using ServiceProvider provider =
      services.BuildServiceProvider(validateScopes: true);
    using IServiceScope scope = provider.CreateScope();

    // Act / Assert
    Assert.Throws<OptionsValidationException>(() =>
      scope.ServiceProvider.GetRequiredService<IMarketScraper>());
  }

  [Theory]
  [InlineData("ProductProcessing:KnownBrands:0", " ")]
  [InlineData("ProductProcessing:BrandAliases:Brand:0", " ")]
  public void DependencyInjection_RejectsInvalidProductProcessingConfiguration(
    string key, string value
  ) {
    // Arrange
    IConfiguration configuration = new ConfigurationBuilder()
      .AddInMemoryCollection(new Dictionary<string, string?> { [key] = value })
      .Build();
    var services = new ServiceCollection();
    services.AddLogging();
    services.AddSingleton(configuration);
    services.AddInfrastructure();
    using ServiceProvider provider = services.BuildServiceProvider(validateScopes: true);
    using IServiceScope scope = provider.CreateScope();

    // Act / Assert
    Assert.Throws<OptionsValidationException>(() =>
      scope.ServiceProvider.GetRequiredService<IRawProductObservationProcessor>());
  }

  private static HttpClient CreateHttpClient(HttpMessageHandler handler) {
    return new HttpClient(handler) {
      BaseAddress = new Uri("http://scraper:8000/"),
    };
  }

  private static HttpClientRequestAdapter CreateAdapter(HttpClient client) {
    return new HttpClientRequestAdapter(
      new AnonymousAuthenticationProvider(),
      parseNodeFactory: new ScraperJsonParseNodeFactory(),
      httpClient: client) {
      BaseUrl = client.BaseAddress!.AbsoluteUri.TrimEnd('/'),
    };
  }

  private static HttpResponseMessage JsonResponse(
    string json,
    HttpStatusCode statusCode = HttpStatusCode.OK,
    string mediaType = MediaTypeNames.Application.Json
  ) {
    return new HttpResponseMessage(statusCode) {
      Content = new StringContent(json, Encoding.UTF8, mediaType),
    };
  }

  private sealed class StubHttpHandler(
    Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send
  ) : HttpMessageHandler {
    public StubHttpHandler(string json)
      : this((_, _) => Task.FromResult(JsonResponse(json))) { }

    protected override Task<HttpResponseMessage> SendAsync(
      HttpRequestMessage request, CancellationToken cancellationToken
    ) => send(request, cancellationToken);
  }
}