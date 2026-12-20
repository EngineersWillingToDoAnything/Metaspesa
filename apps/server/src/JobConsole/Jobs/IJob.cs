using YamlDotNet.RepresentationModel;

namespace Metaspesa.JobConsole.Jobs;

internal interface IJob {
  Task ExecuteAsync(YamlMappingNode parameters);
}