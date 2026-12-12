namespace Metaspesa.MigrationService;

internal static class SeedProfile {
  internal static bool IsIntegration(string? value) =>
    string.Equals(value, "integration", StringComparison.Ordinal);

  internal static bool IsMercadona(string? value) =>
    string.Equals(value, "mercadona", StringComparison.Ordinal);
}