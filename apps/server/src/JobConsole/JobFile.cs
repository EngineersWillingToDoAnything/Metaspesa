using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace Metaspesa.JobConsole;

internal sealed record JobDefinition(string UseCase, YamlMappingNode Parameters);

internal sealed class JobFile(string path) {
  internal JobDefinition Read() {
    YamlMappingNode job = ReadDocument();
    if (job.Children.Count != 3) {
      throw new InvalidDataException("Invalid job. Expected only version, useCase and params.");
    }

    if (Field(job, "version") is not YamlScalarNode { Value: "1" }) {
      throw new InvalidDataException("Invalid job version. Expected version 1.");
    }

    if (Field(job, "useCase") is not YamlScalarNode { Value: string name } || string.IsNullOrWhiteSpace(name)) {
      throw new InvalidDataException("Expected a non-empty useCase.");
    }

    if (Field(job, "params") is not YamlMappingNode parameters) {
      throw new InvalidDataException("Expected a params mapping.");
    }

    return new JobDefinition(name, parameters);
  }

  private static YamlNode? Field(YamlMappingNode job, string key) =>
    job.Children.TryGetValue(key, out YamlNode? node) ? node : null;

  private YamlMappingNode ReadDocument() {
    var yaml = new YamlStream();
    try {
      using StreamReader reader = File.OpenText(path);
      yaml.Load(reader);
    } catch (YamlException ex) {
      throw new InvalidDataException(
        $"Invalid job YAML at line {ex.Start.Line}, column {ex.Start.Column}.", ex);
    } catch (Exception ex) when (
      ex is IOException or UnauthorizedAccessException or ArgumentException
    ) {
      throw new InvalidDataException($"Cannot read job file: {ex.Message}", ex);
    }

    if (yaml.Documents is not [{ RootNode: YamlMappingNode job }]) {
      throw new InvalidDataException("Invalid job. Expected one YAML mapping.");
    }

    return job;
  }
}