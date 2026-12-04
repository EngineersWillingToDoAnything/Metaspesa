using Metaspesa.Application.Abstractions.Markets;
using Metaspesa.Application.Abstractions.Markets.Errors;
using Metaspesa.Infrastructure.Scraping;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace Metaspesa.Infrastructure.UnitTests.Scraping;

public sealed class LoggingProductObservationQuarantineStoreTests {
  [Fact]
  public async Task SaveBatch_LogsOriginalFailureWithCategoryContext() {
    // Arrange
    ILogger<LoggingObservationQuarantineRepository> logger =
      Substitute.For<ILogger<LoggingObservationQuarantineRepository>>();
    logger.IsEnabled(LogLevel.Warning).Returns(true);
    var services = new ServiceCollection();
    services.AddLogging();
    services.AddInfrastructure();
    services.AddSingleton(logger);
    await using ServiceProvider provider = services.BuildServiceProvider(validateScopes: true);
    await using AsyncServiceScope scope = provider.CreateAsyncScope();
    IObservationQuarantineRepository store = scope.ServiceProvider
      .GetRequiredService<IObservationQuarantineRepository>();
    var source = new RawProductObservation("Milk", "unknown", "Dairy", "Milk", "image", null);
    var error = new InvalidObservationPriceException(source.PriceText);
    var failure = new ProductObservationFailure(Guid.CreateVersion7(), source.Category,
      new DateOnly(2026, 12, 4), [source, source with { PriceText = "other" }], error);

    // Act
    await store.SaveBatchAsync([failure], TestContext.Current.CancellationToken);

    // Assert
    NSubstitute.Core.ICall log = Assert.Single(logger.ReceivedCalls(),
      call => call.GetMethodInfo().Name == nameof(ILogger.Log));
    Assert.Same(error, log.GetArguments()[3]);
    IEnumerable<KeyValuePair<string, object?>> state =
      Assert.IsAssignableFrom<IEnumerable<KeyValuePair<string, object?>>>(log.GetArguments()[2]);
    var fields = state.ToDictionary();
    Assert.Equal(failure.MarketId, fields["MarketId"]);
    Assert.Equal(failure.Category, fields["Category"]);
    Assert.Equal(failure.ObservedOn, fields["ObservedOn"]);
    Assert.Equal(failure.Sources.Length, fields["ObservationCount"]);
  }
}