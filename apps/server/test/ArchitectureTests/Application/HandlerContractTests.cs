using Metaspesa.Application.Identity;
using Metaspesa.ArchitectureTests.Dependencies;
using Mono.Cecil;

namespace Metaspesa.ArchitectureTests.Application;

public class HandlerContractTests {
  [Trait("ArchitectureRule", "ARCH-APP-001")]
  [Fact]
  public void EachHandler_ImplementsExactlyOneCommandOrQueryContract() {
    // Arrange
    Type[] handlers = UseCaseHandlers.All;

    // Act
    Type[] violations = [.. handlers.Where(handler =>
      handler.GetInterfaces().Count(UseCaseHandlers.IsContract) != 1)
    ];

    // Assert
    Assert.Empty(violations);
  }

  [Trait("ArchitectureRule", "ARCH-APP-001")]
  [Fact]
  public void UseCaseHandlers_HaveOneHandlerPerSourceFile() {
    // Arrange
    using var module = ModuleDefinition.ReadModule(typeof(LoginUser).Assembly.Location, new ReaderParameters { ReadSymbols = true });
    TypeDefinition[] handlers = [.. UseCaseHandlers.All.Select(handler => module.GetType(DependencyAnalysis.TypeName(handler)))];

    // Act
    string[] violations = [.. handlers
      .Select(handler => (Handler: handler.FullName, Files: SourceLocations.Files(handler)))
      .SelectMany(handler => handler.Files.DefaultIfEmpty().Select(file => (handler.Handler, File: file)))
      .GroupBy(handler => handler.File, StringComparer.Ordinal)
      .Where(group => group.Key is null || group.Count() > 1)
      .Select(group => $"{group.Key ?? "Missing source location"}: {string.Join(", ", group.Select(handler => handler.Handler))}")
    ];

    // Assert
    Assert.Empty(violations);
  }
}