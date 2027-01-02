using Metaspesa.Application.Abstractions.Core;
using Metaspesa.Application.Identity;

namespace Metaspesa.ArchitectureTests.Application;

internal static class UseCaseHandlers {
  internal static readonly Type[] ContractDefinitions = [
    typeof(ICommandHandler<>),
    typeof(ICommandHandler<,>),
    typeof(IQueryHandler<>),
    typeof(IQueryHandler<,>)
  ];

  internal static Type[] All => [.. typeof(LoginUser).Assembly.GetTypes()
    .Where(type => type.IsClass &&
      !type.IsAbstract && (
        type.Name.EndsWith("Handler", StringComparison.Ordinal) ||
        type.GetInterfaces().Any(IsContract)))
  ];

  internal static bool IsContract(Type type) => type.IsGenericType &&
    ContractDefinitions.Contains(type.GetGenericTypeDefinition());
}