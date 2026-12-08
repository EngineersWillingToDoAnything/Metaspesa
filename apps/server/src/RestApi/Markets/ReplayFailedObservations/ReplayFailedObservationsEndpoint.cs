using Metaspesa.Domain.Identity;
using Metaspesa.RestApi.Security;
using UseCase = Metaspesa.Application.Markets.ReplayFailedObservations;

namespace Metaspesa.RestApi.Markets.ReplayFailedObservations;

internal static class ReplayFailedObservationsEndpoint {
  public static IEndpointRouteBuilder MapReplayFailedObservationsEndpoint(
    this IEndpointRouteBuilder endpoints
  ) {
    endpoints.MapPost("/markets/observations/replay", HandleAsync)
      .WithName("ReplayFailedObservations")
      .Produces(StatusCodes.Status200OK)
      .ProducesProblem(StatusCodes.Status400BadRequest)
      .Produces(StatusCodes.Status401Unauthorized)
      .Produces(StatusCodes.Status403Forbidden)
      .ProducesProblem(StatusCodes.Status409Conflict)
      .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
      .ProducesProblem(StatusCodes.Status500InternalServerError)
      .RequireAuthorization(policy => policy
        .RequireAuthenticatedUser()
        .RequireRole(nameof(Role.CatalogAdmin)))
      .AddEndpointFilter<SessionCookieOriginFilter>();
    return endpoints;
  }

  /// <summary>
  /// Replay unresolved catalogue observations for their original observation
  /// date.
  /// </summary>
  /// <remarks>
  /// Requires CatalogAdmin. Reprocesses stored originals across all markets
  /// without scraping.
  /// Session-cookie requests must include an allowed Origin header.
  /// </remarks>
  /// <response code="200">
  /// Replay completed with an empty response body, including when no incidents match.
  /// </response>
  /// <response code="400">Invalid observation date or request.</response>
  /// <response code="401">Authentication is required.</response>
  /// <response code="403">
  /// CatalogAdmin or an allowed session-cookie origin is required.
  /// </response>
  /// <response code="409">
  /// An earlier date has unresolved incidents. Includes requestedDate and earliestUnresolvedDate.
  /// </response>
  /// <response code="422">
  /// Some incidents remain rejected. Successful observations and all replay outcomes have been saved.
  /// </response>
  /// <response code="500">
  /// An unexpected processing or persistence failure occurred.
  /// </response>
  internal static async Task<IResult> HandleAsync(
    ReplayFailedObservationsRequest request,
    UseCase.Handler handler,
    HttpContext httpContext,
    CancellationToken cancellationToken
  ) {
    var command = new UseCase.Command(request.ObservedOn);

    bool resolved = await handler.Handle(command, cancellationToken);

    if (resolved) { return Results.Ok(); }

    return Results.Problem(
      type: "https://metaspesa.app/problems/observation-replay-rejected",
      title: "Some observations remain rejected",
      detail: "Successful observations and the latest incident diagnostics have been saved.",
      statusCode: StatusCodes.Status422UnprocessableEntity,
      extensions: new Dictionary<string, object?> {
        ["code"] = "Market.Observation.ReplayRejected",
        ["traceId"] = httpContext.TraceIdentifier
      });
  }
}