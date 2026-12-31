namespace Metaspesa.Domain.Identity.Errors;

public sealed class UserDoesNotExistException : IdentityDomainException {
  public UserDoesNotExistException()
    : this("User does not exist.") { }

  public UserDoesNotExistException(Guid userId)
    : this($"User '{userId}' does not exist.") { }

  public UserDoesNotExistException(string message)
    : base("Identity.UserDoesNotExist", message) { }

  public UserDoesNotExistException(string message, Exception innerException)
    : base("Identity.UserDoesNotExist", message, innerException) { }
}