using System.Diagnostics;
using Metaspesa.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Metaspesa.MigrationService;

internal class Worker(
  IServiceProvider serviceProvider,
  IHostApplicationLifetime hostApplicationLifetime,
  IConfiguration configuration
) : BackgroundService {
  internal const string ActivitySourceName = "MigrationService";
  private static readonly ActivitySource ActivitySource = new(ActivitySourceName);

  protected override async Task ExecuteAsync(CancellationToken stoppingToken) {
    using Activity? activity = ActivitySource.StartActivity(ActivityKind.Client);

    try {
      using IServiceScope scope = serviceProvider.CreateScope();
      MainContext dbContext = scope.ServiceProvider.GetRequiredService<MainContext>();

      IExecutionStrategy strategy = dbContext.Database.CreateExecutionStrategy();
      await strategy.ExecuteAsync(async () =>
        await dbContext.Database.MigrateAsync(stoppingToken));

      string? seedProfile = configuration["SEED_PROFILE"];
      if (SeedProfile.IsIntegration(seedProfile)) {
        await scope.ServiceProvider.GetRequiredService<IntegrationSeeder>()
          .SeedAsync(stoppingToken);
      } else if (SeedProfile.IsMercadona(seedProfile)) {
        await scope.ServiceProvider.GetRequiredService<MercadonaSeeder>()
          .SeedAsync(stoppingToken);
      }
    } catch (Exception ex) {
      activity?.AddException(ex);
      Environment.ExitCode = 1;
      throw;
    }

    hostApplicationLifetime.StopApplication();
  }
}