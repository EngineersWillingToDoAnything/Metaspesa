using Metaspesa.JobConsole.Jobs;
using Microsoft.Extensions.Logging;

namespace Metaspesa.JobConsole;

internal sealed partial class JobRunner(
  ILogger<JobRunner> logger,
  Func<string, IJob?> resolveJob
) {
  internal async Task<int> RunAsync(string[] args) {
    if (args.Length != 1) {
      LogConfigurationError("Usage: JobConsole <job.yaml>");
      return 2;
    }

    try {
      JobDefinition definition = new JobFile(args[0]).Read();
      IJob? job = resolveJob(definition.UseCase);
      if (job is null) {
        LogConfigurationError("Unsupported useCase.");
        return 2;
      }

      await job.ExecuteAsync(definition.Parameters);
      return 0;
    } catch (InvalidDataException ex) {
      LogConfigurationError(ex.Message);
      return 2;
    } catch (InvalidOperationException ex) {
      LogFailure(ex.Message);
    }

    return 1;
  }

  [LoggerMessage(
    LogLevel.Error,
    "Configuration error: {Reason}")]
  private partial void LogConfigurationError(string reason);

  [LoggerMessage(
    LogLevel.Error,
    "Job failed: {Reason}")]
  private partial void LogFailure(string reason);
}