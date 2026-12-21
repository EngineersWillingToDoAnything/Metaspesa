using Metaspesa.Database;
using Metaspesa.JobConsole;
using Metaspesa.JobConsole.Jobs;
using Metaspesa.ServiceDefaults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

HostApplicationBuilder builder = Host.CreateApplicationBuilder();
builder.Logging.ClearProviders();
builder.ConfigureOpenTelemetry("metaspesa-job-console");
builder.Logging.AddConsole(options => options.LogToStandardErrorThreshold = LogLevel.Error);
builder.Logging.AddFilter(DbLoggerCategory.Database.Command.Name, LogLevel.Warning);

if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("POSTGRES_CONNECTION_STRING"))) {
  builder.Services.AddScoped<MainContext>(_ =>
    throw new InvalidDataException("POSTGRES_CONNECTION_STRING is required."));
} else {
  builder.Services.AddDatabase();
}

builder.Services.AddScoped<MigrationHistory>();
builder.Services.AddKeyedScoped<IJob, MigrationJob>("migrate");

using IHost host = builder.Build();
await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
IServiceProvider services = scope.ServiceProvider;
var runner = new JobRunner(
  services.GetRequiredService<ILogger<JobRunner>>(),
  services.GetKeyedService<IJob>);
return await runner.RunAsync(args);
