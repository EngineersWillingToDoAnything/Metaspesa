using System.Reflection;
using Metaspesa.Application.Identity;
using Metaspesa.ArchitectureTests.Dependencies;
using Metaspesa.Domain.Identity;
using Metaspesa.Domain.Markets;
using Metaspesa.Domain.Shopping;

namespace Metaspesa.ArchitectureTests.Persistence;

public class RepositoryContractTests {
  [Trait("ArchitectureRule", "ARCH-REP-001")]
  [Theory]
  [InlineData(typeof(User))]
  [InlineData(typeof(Brand))]
  [InlineData(typeof(Market))]
  [InlineData(typeof(Product))]
  [InlineData(typeof(ShoppingList))]
  [InlineData(typeof(Purchase))]
  public void AggregateRoot_HasExactlyOneSpecificWriteRepository(
    Type aggregateType
  ) {
    // Arrange
    Type[] interfaces = [.. typeof(LoginUser).Assembly.GetTypes().Where(type => type.IsInterface)];

    // Act
    Type[] repositories = [.. interfaces.Where(contract => contract.GetMethods()
      .Where(method => method.Name is "SaveAsync" or "SaveBatchAsync")
      .SelectMany(method => method.GetParameters())
      .SelectMany(parameter => ExpandType(parameter.ParameterType))
      .Contains(aggregateType))
    ];

    // Assert
    Assert.Single(repositories);
  }

  [Trait("ArchitectureRule", "ARCH-REP-001")]
  [Fact]
  public void Repositories_WriteThroughAggregateSaveMethods() {
    var database = Assembly.Load("Database");
    DependencyAnalysis.MethodUse[] violations = [.. DependencyAnalysis.MethodUses(database)
      .Where(call => call.OwnerType.StartsWith("Metaspesa.Database.Repositories.", StringComparison.Ordinal))
      .Where(call => call.Target.StartsWith("Microsoft.EntityFrameworkCore.", StringComparison.Ordinal))
      .Where(call => call.Method is "SaveChanges" or "SaveChangesAsync" or
        "ExecuteSql" or "ExecuteSqlAsync" or "ExecuteSqlRaw" or "ExecuteSqlRawAsync" or
        "ExecuteSqlInterpolated" or "ExecuteSqlInterpolatedAsync" or
        "ExecuteUpdate" or "ExecuteUpdateAsync" or "ExecuteDelete" or "ExecuteDeleteAsync")
      .Where(call => !IsSaveImplementation(call))];

    Assert.Empty(violations);
  }

  private static bool IsSaveImplementation(DependencyAnalysis.MethodUse call) {
    if (IsCaller(call, "SaveAsync") || IsCaller(call, "SaveBatchAsync")) {
      return true;
    }

    return call.OwnerType == "Metaspesa.Database.Repositories.PostgreSqlProductRepository" &&
      (IsCaller(call, "InsertProductsAsync") || IsCaller(call, "InsertFormatsAsync") ||
       IsCaller(call, "UpdateObservationDatesAsync") || IsCaller(call, "InsertSnapshotsAsync"));
  }

  private static bool IsCaller(DependencyAnalysis.MethodUse call, string method) =>
    call.Caller.Contains($"::{method}(", StringComparison.Ordinal) ||
    call.Caller.Contains($"/<{method}>", StringComparison.Ordinal);

  [Trait("ArchitectureRule", "ARCH-REP-001")]
  [Fact]
  public void Application_DoesNotExposeGenericRepositoryContracts() {
    // Arrange
    Type[] interfaces = [..
      typeof(LoginUser).Assembly.GetExportedTypes().Where(type => type.IsInterface)
    ];

    // Act
    Type[] genericRepositories = [.. interfaces
      .Where(type => type.IsGenericType)
      .Where(type => type.Name.Split('`')[0].EndsWith("Repository", StringComparison.Ordinal))
    ];

    // Assert
    Assert.Empty(genericRepositories);
  }

  [Trait("ArchitectureRule", "ARCH-REP-002")]
  [Fact]
  public void RepositoryContracts_LiveInApplicationAbstractions() {
    // Arrange
    Type[] repositories = [.. typeof(LoginUser).Assembly.GetTypes()
      .Where(type => type.IsInterface &&
        type.Name.EndsWith("Repository", StringComparison.Ordinal))
    ];

    // Act
    Type[] violations = [.. repositories.Where(type => type.Namespace is null ||
      !type.Namespace.StartsWith("Metaspesa.Application.Abstractions.", StringComparison.Ordinal))
    ];

    // Assert
    Assert.Empty(violations);
  }

  private static IEnumerable<Type> ExpandType(Type type) {
    yield return type;
    foreach (Type argument in type.GetGenericArguments()) {
      foreach (Type nested in ExpandType(argument)) {
        yield return nested;
      }
    }
  }
}