using Metaspesa.Database;
using Metaspesa.MigrationService;
using Metaspesa.ServiceDefaults;

HostApplicationBuilder builder = Host.CreateApplicationBuilder(args);

builder.Services.AddHostedService<Worker>();
builder.Services.AddScoped<IntegrationSeeder>();
builder.Services.AddScoped<MercadonaSeeder>();

builder.AddServiceDefaults("metaspesa-migration-service");
builder.Services.AddDatabase();

IHost host = builder.Build();

await host.RunAsync();
