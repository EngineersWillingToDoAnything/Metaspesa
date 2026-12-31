using Metaspesa.Domain.Identity.Errors;

namespace Metaspesa.Domain.Identity;

public readonly record struct DisplayName {
  public string Value { get; }

  internal DisplayName(string value) {
    Value = value;
  }

  public static DisplayName Create(string value) {
    string? name = value?.Trim();
    if (string.IsNullOrEmpty(name)) {
      throw new InvalidDisplayNameException();
    }

    return new DisplayName(name);
  }
}