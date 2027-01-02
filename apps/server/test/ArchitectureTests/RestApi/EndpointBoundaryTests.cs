using System.Reflection;
using Metaspesa.ArchitectureTests.Application;
using Metaspesa.ArchitectureTests.Dependencies;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace Metaspesa.ArchitectureTests.RestApi;

public class EndpointBoundaryTests {
  [Trait("ArchitectureRule", "ARCH-API-002")]
  [Fact]
  public void EndpointAdapters_HaveAtMostOneUseCaseInvocationSite() {
    // Arrange
    var restApi = Assembly.Load("RestApi");
    string[] handlers = [.. UseCaseHandlers.All.Select(DependencyAnalysis.TypeName)];

    // Act
    string[] violations = [.. DependencyAnalysis.MethodUses(restApi)
      .Where(call => call.OwnerType.EndsWith("Endpoint", StringComparison.Ordinal))
      .Where(call => handlers.Contains(call.Target) && call.Method == "Handle")
      .GroupBy(call => call.OwnerType)
      .Where(group => group.Count() > 1)
      .Select(group => group.Key)
    ];

    // Assert
    Assert.Empty(violations);
  }

  [Trait("ArchitectureRule", "ARCH-API-002")]
  [Fact]
  public void HttpRoutes_HaveOneRegistrationPerSourceFile() {
    // Arrange
    using var module = ModuleDefinition.ReadModule(Assembly.Load("RestApi").Location, new ReaderParameters { ReadSymbols = true });

    // Act
    string[] violations = [.. module.GetTypes()
      .SelectMany(type => type.Methods)
      .Where(method => method.HasBody)
      .SelectMany(method => method.Body.Instructions
        .Where(IsHttpRouteRegistration)
        .Select(instruction => (
          Method: method.FullName,
          File: SourceLocations.VisiblePoints(method).LastOrDefault(point => point.Offset <= instruction.Offset)?.Document.Url)))
      .GroupBy(route => route.File, StringComparer.Ordinal)
      .Where(group => group.Key is null || group.Count() > 1)
      .Select(group => $"{group.Key ?? "Missing source location"}: {string.Join(", ", group.Select(route => route.Method))}")
    ];

    // Assert
    Assert.Empty(violations);
  }

  private static bool IsHttpRouteRegistration(Instruction instruction) =>
    instruction.OpCode == OpCodes.Call &&
    instruction.Operand is MethodReference method &&
    method.DeclaringType.FullName == "Microsoft.AspNetCore.Builder.EndpointRouteBuilderExtensions" &&
    method.Name is "MapGet" or "MapPost" or "MapPut" or "MapPatch" or "MapDelete" or "MapMethods" or "Map";
}