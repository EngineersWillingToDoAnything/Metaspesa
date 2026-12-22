using System.Diagnostics.CodeAnalysis;
using Metaspesa.JobConsole.Jobs;
using Microsoft.Extensions.Logging;

namespace Metaspesa.JobConsole;

internal sealed partial class JobRunner(
  ILogger<JobRunner> logger,
  Func<string, IJob?> resolveJob
) {
  [SuppressMessage("Design", "CA1031:Do not catch general exception types",
    Justification = "The console boundary reports failed Jobs and exits with a failure status.")]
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
    } catch (Exception ex) {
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