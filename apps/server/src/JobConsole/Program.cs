using Metaspesa.Application.Markets;
using Metaspesa.Database;
using Metaspesa.Infrastructure;
using Metaspesa.JobConsole;
using Metaspesa.JobConsole.Jobs;
using Metaspesa.ServiceDefaults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("POSTGRES_CONNECTION_STRING"))) {
  await Console.Error.WriteLineAsync("Configuration error: POSTGRES_CONNECTION_STRING is required.");
  return 2;
}

HostApplicationBuilder builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings {
  ContentRootPath = AppContext.BaseDirectory,
});
builder.Logging.ClearProviders();
builder.ConfigureOpenTelemetry("metaspesa-job-console");
builder.Logging.AddConsole(options => options.LogToStandardErrorThreshold = LogLevel.Error);
builder.Logging.AddFilter(DbLoggerCategory.Database.Command.Name, LogLevel.Warning);

builder.Services.AddPersistence()
  .AddLocalSecrets()
  .AddScraping();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<ScrapeMarketProducts.Handler>();

builder.Services.AddScoped<MigrationHistory>();
builder.Services.AddKeyedScoped<IJob, MigrationJob>("migrate");
builder.Services.AddKeyedScoped<IJob, ScrapeJob>("scrape");

using IHost host = builder.Build();
await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
IServiceProvider services = scope.ServiceProvider;
var runner = new JobRunner(
  services.GetRequiredService<ILogger<JobRunner>>(),
  services.GetKeyedService<IJob>);
return await runner.RunAsync(args);
