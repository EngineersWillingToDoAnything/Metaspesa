using System.Text.RegularExpressions;
using Metaspesa.Domain.Identity.Errors;

namespace Metaspesa.Domain.Identity;

public readonly partial record struct Username {
  public string Value { get; }

  public Username(string value) {
    Value = value;
  }

  public static Username Create(string value) {
    bool isValid = !string.IsNullOrWhiteSpace(value) &&
      ValidUsernameRegex().IsMatch(value.Trim());
    if (!isValid) {
      throw new InvalidUsernameException(value);
    }

    return new Username(value.Trim());
  }

  public static Username FromMention(string value) {
    if (string.IsNullOrEmpty(value)) {
      throw new InvalidUsernameException(value);
    }

    string mention = value.Trim();
    if (mention.StartsWith('@', StringComparison.Ordinal)) {
      mention = mention[1..];
    }
    return Create(mention);
  }

  public override string ToString() => Value;
  [GeneratedRegex(@"^[a-zA-Z0-9_]+$")]
  private static partial Regex ValidUsernameRegex();
}