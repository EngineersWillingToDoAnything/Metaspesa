using Metaspesa.RestApi.Brands.CreateBrand;
using Metaspesa.RestApi.Markets.CreateMarket;
using Metaspesa.RestApi.Markets.GetMarkets;
using Metaspesa.RestApi.Markets.GetProducts;
using Metaspesa.RestApi.Markets.ReplayFailedObservations;

namespace Metaspesa.RestApi.Markets;

internal static class MarketEndpoints {
  public static IEndpointRouteBuilder MapMarketEndpoints(
    this IEndpointRouteBuilder endpoints
  ) {
    RouteGroupBuilder api = endpoints.MapGroup("/api/v1")
      .WithTags("Markets");
    api.MapGetMarketsEndpoint();
    api.MapQueryProductsEndpoint();
    api.MapCreateMarketEndpoint();
    api.MapCreateBrandEndpoint();
    api.MapReplayFailedObservationsEndpoint();
    return endpoints;
  }
}