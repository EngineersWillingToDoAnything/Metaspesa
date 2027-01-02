using Mono.Cecil;
using Mono.Cecil.Cil;

namespace Metaspesa.ArchitectureTests.Dependencies;

internal static class SourceLocations {
  internal static string[] Files(TypeDefinition type) => [.. Methods(type)
    .SelectMany(VisiblePoints)
    .Select(point => point.Document.Url)
    .Distinct(StringComparer.Ordinal)
  ];

  internal static IEnumerable<SequencePoint> VisiblePoints(MethodDefinition method) =>
    method.DebugInformation.SequencePoints.Where(point => !point.IsHidden);

  private static IEnumerable<MethodDefinition> Methods(TypeDefinition type) =>
    type.Methods.Concat(type.NestedTypes.SelectMany(Methods));
}