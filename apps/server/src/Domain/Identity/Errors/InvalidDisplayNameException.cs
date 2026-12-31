namespace Metaspesa.Domain.Identity.Errors;

public sealed class InvalidDisplayNameException : IdentityDomainException {
  public InvalidDisplayNameException()
    : this("Enter a display name.") { }

  public InvalidDisplayNameException(string message)
    : base("Identity.InvalidDisplayName", message) { }

  public InvalidDisplayNameException(string message, Exception innerException)
    : base("Identity.InvalidDisplayName", message, innerException) { }
}