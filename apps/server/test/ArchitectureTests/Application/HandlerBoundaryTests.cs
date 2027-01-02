using System.Reflection;
using Metaspesa.Application.Identity;
using Metaspesa.ArchitectureTests.Dependencies;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace Metaspesa.ArchitectureTests.Application;

public class HandlerBoundaryTests {
  [Trait("ArchitectureRule", "ARCH-APP-001")]
  [Fact]
  public void Application_DoesNotInvokeOtherUseCaseHandlers() {
    // Arrange
    Assembly assembly = typeof(LoginUser).Assembly;
    string[] handlers = [.. UseCaseHandlers.All.Select(DependencyAnalysis.TypeName)];
    string[] contracts = [.. UseCaseHandlers.ContractDefinitions.Select(DependencyAnalysis.TypeName)];

    // Act
    DependencyAnalysis.MethodUse[] violations = [.. DependencyAnalysis
      .MethodUses(assembly)
      .Where(call => call.Method == "Handle")
      .Where(call => handlers.Contains(call.Target) || contracts.Contains(call.Target))
    ];

    // Assert
    Assert.Empty(violations);
  }

  [Trait("ArchitectureRule", "ARCH-APP-001")]
  [Fact]
  public void HandlerConstructors_DoNotReceiveOtherUseCaseHandlers() {
    // Arrange
    Type[] handlers = UseCaseHandlers.All;

    // Act
    string[] violations = [.. handlers
      .SelectMany(type => type.GetConstructors())
      .SelectMany(constructor => constructor.GetParameters())
      .Where(parameter => handlers.Contains(parameter.ParameterType) ||
        UseCaseHandlers.IsContract(parameter.ParameterType))
      .Select(parameter => $"{parameter.Member.DeclaringType}: {parameter.Name}")
    ];

    // Assert
    Assert.Empty(violations);
  }

  [Trait("ArchitectureRule", "ARCH-APP-002")]
  [Fact]
  public void HandlerFields_AreNotAssignedOutsideConstructors() {
    // Arrange
    using var module = ModuleDefinition.ReadModule(typeof(LoginUser).Assembly.Location);
    string[] handlers = [.. UseCaseHandlers.All.Select(DependencyAnalysis.TypeName)];

    // Act
    string[] assignments = [.. module.GetTypes()
      .SelectMany(type => type.Methods)
      .Where(method => method.HasBody && !method.IsConstructor)
      .SelectMany(method => method.Body.Instructions
        .Where(instruction =>
          instruction.OpCode == OpCodes.Stfld &&
          instruction.Operand is FieldReference field &&
          handlers.Contains(field.DeclaringType.FullName))
        .Select(instruction => $"{method.FullName}: {instruction.Operand}"))
    ];

    // Assert
    Assert.Empty(assignments);
  }
}