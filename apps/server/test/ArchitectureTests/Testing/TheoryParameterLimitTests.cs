using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Metaspesa.ArchitectureTests.Testing;

public class TheoryParameterLimitTests {
  private const int ParameterLimit = 2;

  [Fact]
  public void XunitTheories_UseAtMostTwoParametersExceptForExistingCases() {
    // Arrange
    string testRoot = FindTestRoot();
    string[] baseline = File.ReadAllLines(Path.Combine(
      AppContext.BaseDirectory, "Testing", "TheoryParameterLimitBaseline.txt"));

    // Act
    string[] overLimit = [.. Directory.EnumerateFiles(testRoot, "*.cs", SearchOption.AllDirectories)
      .Select(path => Path.GetRelativePath(testRoot, path).Replace('\\', '/'))
      .Where(path => !path.Split('/').Any(segment => segment is "bin" or "obj"))
      .SelectMany(path => FindOverLimitTheories(testRoot, path))
      .Order(StringComparer.Ordinal)];

    // Assert
    string[] added = [.. overLimit.Except(baseline, StringComparer.Ordinal)];
    string[] removed = [.. baseline.Except(overLimit, StringComparer.Ordinal)];
    Assert.True(added.Length == 0 && removed.Length == 0, $"""
      Keep new xUnit theories to two parameters.
      Over the limit: {string.Join(Environment.NewLine, added.Prepend(""))}
      Remove from the baseline: {string.Join(Environment.NewLine, removed.Prepend(""))}
      """);
  }

  private static IEnumerable<string> FindOverLimitTheories(string testRoot, string path) {
    CompilationUnitSyntax source = CSharpSyntaxTree.ParseText(
      File.ReadAllText(Path.Combine(testRoot, path))).GetCompilationUnitRoot();
    return source.DescendantNodes().OfType<MethodDeclarationSyntax>()
      .Where(method => method.ParameterList.Parameters.Count > ParameterLimit &&
        method.AttributeLists.SelectMany(list => list.Attributes).Any(IsTheory))
      .Select(method => $"{path}:{method.Identifier.ValueText}/{method.ParameterList.Parameters.Count}");
  }

  private static bool IsTheory(AttributeSyntax attribute) {
    SimpleNameSyntax? name = attribute.Name switch {
      QualifiedNameSyntax qualified => qualified.Right,
      AliasQualifiedNameSyntax alias => alias.Name,
      SimpleNameSyntax simple => simple,
      _ => null,
    };
    return name?.Identifier.ValueText is "Theory" or "TheoryAttribute";
  }

  private static string FindTestRoot() {
    var directory = new DirectoryInfo(AppContext.BaseDirectory);
    while (directory is not null) {
      if (File.Exists(Path.Combine(directory.FullName, "Metaspesa.slnx"))) {
        return Path.Combine(directory.FullName, "test");
      }

      directory = directory.Parent;
    }

    throw new DirectoryNotFoundException("Cannot locate the server solution for the source checks.");
  }
}