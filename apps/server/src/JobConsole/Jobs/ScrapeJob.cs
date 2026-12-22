using Metaspesa.Application.Markets;
using Microsoft.Extensions.Logging;
using YamlDotNet.RepresentationModel;

namespace Metaspesa.JobConsole.Jobs;

internal sealed partial class ScrapeJob(
  ScrapeMarketProducts.Handler handler,
  ILogger<ScrapeJob> logger
) : IJob {
  public async Task ExecuteAsync(YamlMappingNode parameters) {
    if (parameters.Children.Count != 2) {
      throw new InvalidDataException("Scrape expects only market and postalCode parameters.");
    }

    string market = RequiredParameter(parameters, "market");
    string postalCode = RequiredParameter(parameters, "postalCode");
    LogStarted(market, postalCode);
    await handler.Handle(new(market, postalCode));
    LogCompleted(market);
  }

  private static string RequiredParameter(
    YamlMappingNode parameters, string key
  ) {
    if (parameters.Children.TryGetValue(key, out YamlNode? node) &&
      node is YamlScalarNode { Value: string value } && !string.IsNullOrWhiteSpace(value)) {
      return value.Trim();
    }

    throw new InvalidDataException($"Scrape requires a non-empty {key} parameter.");
  }

  [LoggerMessage(
    LogLevel.Information,
    "Scraping market '{Market}' at postal code '{PostalCode}'.")]
  private partial void LogStarted(string market, string postalCode);

  [LoggerMessage(
    LogLevel.Information,
    "Finished scraping market '{Market}'.")]
  private partial void LogCompleted(string market);
}