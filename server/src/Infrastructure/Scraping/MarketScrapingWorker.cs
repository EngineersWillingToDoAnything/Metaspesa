using System.Diagnostics.CodeAnalysis;
using Metaspesa.Application.Markets;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Metaspesa.Infrastructure.Scraping;

internal sealed partial class MarketScrapingWorker(
  IServiceScopeFactory scopeFactory,
  IOptions<MarketScrapingOptions> options,
  TimeProvider timeProvider,
  ILogger<MarketScrapingWorker> logger
) : BackgroundService {
  protected override async Task ExecuteAsync(CancellationToken stoppingToken) {
    MarketScrapingOptions settings = options.Value;
    if (!settings.Enabled) {
      return;
    }

    using var timer = new PeriodicTimer(settings.Interval, timeProvider);
    do {
      foreach (string market in settings.Markets) {
        await RunMarketAsync(market, settings.PostalCode, stoppingToken);
      }
    } while (await timer.WaitForNextTickAsync(stoppingToken));
  }

  [SuppressMessage(
    "Design",
    "CA1031:Do not catch general exception types",
    Justification = "Log failed markets and continue later runs.")]
  private async Task RunMarketAsync(
    string market,
    string postalCode,
    CancellationToken stoppingToken
  ) {
    try {
      await using AsyncServiceScope scope = scopeFactory.CreateAsyncScope();
      ScrapeMarketProducts.Handler handler = scope.ServiceProvider
        .GetRequiredService<ScrapeMarketProducts.Handler>();
      LogStarted(market, postalCode);
      await handler.Handle(new(market, postalCode), stoppingToken);
      LogCompleted(market);
    } catch (OperationCanceledException)
      when (stoppingToken.IsCancellationRequested) {
      throw;
    } catch (Exception error) {
      LogFailed(error, market);
    }
  }

  [LoggerMessage(Level = LogLevel.Information,
    Message = "Scraping market '{Market}' at postal code '{PostalCode}'.")]
  private partial void LogStarted(string market, string postalCode);

  [LoggerMessage(Level = LogLevel.Information,
    Message = "Finished scraping market '{Market}'.")]
  private partial void LogCompleted(string market);

  [LoggerMessage(Level = LogLevel.Error,
    Message = "Scraping market '{Market}' failed.")]
  private partial void LogFailed(Exception error, string market);
}