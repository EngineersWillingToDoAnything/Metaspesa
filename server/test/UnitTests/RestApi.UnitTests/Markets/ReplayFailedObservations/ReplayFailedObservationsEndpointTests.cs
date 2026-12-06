using System.Security.Claims;
using System.Text.Json;
using Metaspesa.Application.Abstractions.Markets;
using Metaspesa.Application.Abstractions.Markets.Errors;
using Metaspesa.Infrastructure;
using Metaspesa.RestApi.Markets.ReplayFailedObservations;
using Metaspesa.RestApi.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using UseCase = Metaspesa.Application.Markets.ReplayFailedObservations;

namespace Metaspesa.RestApi.UnitTests.Markets.ReplayFailedObservations;

public static class ReplayFailedObservationsEndpointTests {
  [Theory]
  [InlineData(false, "CatalogAdmin", false)]
  [InlineData(true, "Shopper", false)]
  [InlineData(true, "CatalogAdmin", true)]
  public static async Task Endpoint_RequiresAuthenticatedCatalogAdmin(
    bool authenticated, string role, bool expected
  ) {
    // Arrange
    WebApplicationBuilder builder = WebApplication.CreateBuilder();
    builder.Services.AddAuthorization();
    builder.Services.AddScoped<UseCase.Handler>();
    builder.Services.Configure<SessionCookieOptions>(_ => { });
    builder.Services.Configure<BrowserSecurityOptions>(_ => { });
    builder.Services.AddScoped<AllowedOriginFilter>();
    await using WebApplication app = builder.Build();
    app.MapReplayFailedObservationsEndpoint();
    Endpoint endpoint = ((IEndpointRouteBuilder)app).DataSources.SelectMany(source => source.Endpoints).Single();
    AuthorizationPolicy policy = endpoint.Metadata.GetMetadata<AuthorizationPolicy>()!;
    var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, role)], authenticated ? "test" : null));
    IAuthorizationService authorization = app.Services.GetRequiredService<IAuthorizationService>();

    // Act
    AuthorizationResult result = await authorization.AuthorizeAsync(principal, null, policy);

    // Assert
    Assert.Equal(expected, result.Succeeded);
  }

  [Fact]
  public static async Task Endpoint_ForwardsOriginalObservationDate() {
    // Arrange
    var date = new DateOnly(2001, 1, 20);
    IObservationQuarantineRepository incidents = Substitute.For<IObservationQuarantineRepository>();
    incidents.GetUnresolvedAsync(date, Arg.Any<CancellationToken>())
      .Returns([]);
    var handler = new UseCase.Handler(incidents, Substitute.For<IRawProductObservationProcessor>(),
      Substitute.For<IBrandRepository>(), Substitute.For<IProductRepository>(), TimeProvider.System);

    // Act
    await ReplayFailedObservationsEndpoint.HandleAsync(new(date), handler, new DefaultHttpContext(), TestContext.Current.CancellationToken);

    // Assert
    await incidents.Received(1).GetUnresolvedAsync(date, TestContext.Current.CancellationToken);
  }

  [Fact]
  public static async Task Endpoint_ReturnsEmptySuccessForEmptyDay() {
    // Arrange
    var date = new DateOnly(2001, 1, 20);
    IObservationQuarantineRepository incidents = Substitute.For<IObservationQuarantineRepository>();
    incidents.GetUnresolvedAsync(date, Arg.Any<CancellationToken>())
      .Returns([]);
    var handler = new UseCase.Handler(incidents, Substitute.For<IRawProductObservationProcessor>(),
      Substitute.For<IBrandRepository>(), Substitute.For<IProductRepository>(), TimeProvider.System);

    // Act
    IResult result = await ReplayFailedObservationsEndpoint.HandleAsync(new(date), handler, new DefaultHttpContext(), TestContext.Current.CancellationToken);

    // Assert
    Assert.IsType<Ok>(result);
  }

  [Fact]
  public static void Request_RejectsMarketFilter() {
    // Arrange
    const string json = """{"ObservedOn":"2001-01-20","MarketId":"00000000-0000-0000-0000-000000000001"}""";

    // Act
    static void action() => JsonSerializer.Deserialize<ReplayFailedObservationsRequest>(json);

    // Assert
    Assert.Throws<JsonException>(action);
  }

  [Fact]
  public static async Task Endpoint_ReturnsUnprocessableEntityWhenIncidentsRemainRejected() {
    // Arrange
    var date = new DateOnly(2001, 1, 20);
    var source = new RawProductObservation("Milk", "invalid", "Dairy", "Milk", "image", null);
    var error = new InvalidObservationPriceException(source.PriceText);
    var incident = QuarantinedProductObservation.Create(new ProductObservationFailure(
      Guid.CreateVersion7(), source.Category, date, [source], error));
    IObservationQuarantineRepository incidents = Substitute.For<IObservationQuarantineRepository>();
    incidents.GetUnresolvedAsync(date, Arg.Any<CancellationToken>())
      .Returns([incident]);
    IRawProductObservationProcessor processor = Substitute.For<IRawProductObservationProcessor>();
    processor.Process(source).Returns(_ => throw error);
    var handler = new UseCase.Handler(incidents, processor, Substitute.For<IBrandRepository>(),
      Substitute.For<IProductRepository>(), TimeProvider.System);
    var context = new DefaultHttpContext { TraceIdentifier = "replay-test-trace" };

    // Act
    IResult result = await ReplayFailedObservationsEndpoint.HandleAsync(new(date), handler, context, TestContext.Current.CancellationToken);

    // Assert
    Assert.Equal(StatusCodes.Status422UnprocessableEntity, ((ProblemHttpResult)result).ProblemDetails.Status);
  }

  [Fact]
  public static async Task Endpoint_ReturnsStableCodeForRejectedReplay() {
    // Arrange
    var date = new DateOnly(2001, 1, 20);
    var source = new RawProductObservation("Milk", "invalid", "Dairy", "Milk", "image", null);
    var error = new InvalidObservationPriceException(source.PriceText);
    var incident = QuarantinedProductObservation.Create(new ProductObservationFailure(
      Guid.CreateVersion7(), source.Category, date, [source], error));
    IObservationQuarantineRepository incidents = Substitute.For<IObservationQuarantineRepository>();
    incidents.GetUnresolvedAsync(date, Arg.Any<CancellationToken>())
      .Returns([incident]);
    IRawProductObservationProcessor processor = Substitute.For<IRawProductObservationProcessor>();
    processor.Process(source).Returns(_ => throw error);
    var handler = new UseCase.Handler(incidents, processor, Substitute.For<IBrandRepository>(),
      Substitute.For<IProductRepository>(), TimeProvider.System);
    var context = new DefaultHttpContext { TraceIdentifier = "replay-test-trace" };

    // Act
    IResult result = await ReplayFailedObservationsEndpoint.HandleAsync(new(date), handler, context, TestContext.Current.CancellationToken);

    // Assert
    Assert.Equal("Market.Observation.ReplayRejected", ((ProblemHttpResult)result).ProblemDetails.Extensions["code"]);
  }

  [Fact]
  public static async Task Endpoint_IncludesTraceIdentifierForRejectedReplay() {
    // Arrange
    var date = new DateOnly(2001, 1, 20);
    var source = new RawProductObservation("Milk", "invalid", "Dairy", "Milk", "image", null);
    var error = new InvalidObservationPriceException(source.PriceText);
    var incident = QuarantinedProductObservation.Create(new ProductObservationFailure(
      Guid.CreateVersion7(), source.Category, date, [source], error));
    IObservationQuarantineRepository incidents = Substitute.For<IObservationQuarantineRepository>();
    incidents.GetUnresolvedAsync(date, Arg.Any<CancellationToken>())
      .Returns([incident]);
    IRawProductObservationProcessor processor = Substitute.For<IRawProductObservationProcessor>();
    processor.Process(source).Returns(_ => throw error);
    var handler = new UseCase.Handler(incidents, processor, Substitute.For<IBrandRepository>(),
      Substitute.For<IProductRepository>(), TimeProvider.System);
    var context = new DefaultHttpContext { TraceIdentifier = "replay-test-trace" };

    // Act
    IResult result = await ReplayFailedObservationsEndpoint.HandleAsync(new(date), handler, context, TestContext.Current.CancellationToken);

    // Assert
    Assert.Equal(context.TraceIdentifier, ((ProblemHttpResult)result).ProblemDetails.Extensions["traceId"]);
  }
}