using Metaspesa.JobConsole.Jobs;
using Microsoft.Extensions.Logging.Abstractions;
using YamlDotNet.RepresentationModel;

namespace Metaspesa.JobConsole.IntegrationTests;

public class JobRunnerTests {
  [Fact]
  public async Task RunAsync_PassesParametersToTheSelectedJob() {
    var job = new RecordingJob();
    var runner = new JobRunner(NullLogger<JobRunner>.Instance, name => name == "example" ? job : null);

    string path = Path.GetTempFileName();
    try {
      await File.WriteAllTextAsync(path, "version: 1\nuseCase: example\nparams: {market: north}",
        TestContext.Current.CancellationToken);

      Assert.Equal(0, await runner.RunAsync([path]));
      Assert.Equal("north", job.Market);
    } finally {
      File.Delete(path);
    }
  }

  [Fact]
  public async Task RunAsync_RejectsWrongArgumentCountBeforeResolvingJobs() {
    var runner = new JobRunner(NullLogger<JobRunner>.Instance, _ => throw new InvalidOperationException());

    Assert.Equal(2, await runner.RunAsync([]));
    Assert.Equal(2, await runner.RunAsync(["one.yaml", "two.yaml"]));
  }

  [Fact]
  public async Task RunAsync_RejectsUnregisteredUseCase() {
    var runner = new JobRunner(NullLogger<JobRunner>.Instance, _ => null);
    Assert.Equal(2, await runner.RunAsync([MigrationFile]));
  }

  [Fact]
  public async Task RunAsync_ReportsConfigurationFailureWhenResolvingJob() {
    var runner = new JobRunner(NullLogger<JobRunner>.Instance,
      _ => throw new InvalidDataException("Missing credentials."));

    Assert.Equal(2, await runner.RunAsync([MigrationFile]));
  }

  [Fact]
  public async Task RunAsync_ReturnsFailureWhenTheJobFails() {
    var runner = new JobRunner(NullLogger<JobRunner>.Instance, _ => new FailingJob());
    Assert.Equal(1, await runner.RunAsync([MigrationFile]));
  }

  private static string MigrationFile => Path.Combine(AppContext.BaseDirectory, "migrate.yaml");

  private sealed class RecordingJob : IJob {
    internal string? Market { get; private set; }

    public Task ExecuteAsync(YamlMappingNode parameters) {
      Market = ((YamlScalarNode)parameters["market"]).Value;
      return Task.CompletedTask;
    }
  }

  private sealed class FailingJob : IJob {
    public Task ExecuteAsync(YamlMappingNode parameters) =>
      Task.FromException(new InvalidOperationException("Migration failed."));
  }
}