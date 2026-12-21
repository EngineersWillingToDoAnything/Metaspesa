using Metaspesa.Database;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

namespace Metaspesa.JobConsole.IntegrationTests;

internal sealed class JobDatabase : IAsyncLifetime {
  private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17-alpine").Build();
  internal MainContext Context { get; private set; } = null!;

  public async ValueTask InitializeAsync() {
    await _container.StartAsync(TestContext.Current.CancellationToken);
    Context = new MainContext(new DbContextOptionsBuilder<MainContext>()
      .UseNpgsql(_container.GetConnectionString()).Options);
  }

  public async ValueTask DisposeAsync() {
    if (Context is not null) {
      await Context.DisposeAsync();
    }
    await _container.DisposeAsync();
  }
}