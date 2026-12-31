using Metaspesa.Domain.SharedKernel;

namespace Metaspesa.Domain.Identity;

public class User : AggregateRoot {
  public UserId Id { get; }
  public Username Username { get; }
  public PasswordHash PasswordHash { get; private set; }
  public Role Role { get; private set; }
  private DisplayName _displayName;

  private User(
    UserId id, Username username, PasswordHash passwordHash, Role role, DisplayName displayName
  ) {
    Id = id;
    Username = username;
    PasswordHash = passwordHash;
    Role = role;
    _displayName = displayName;
  }

  public static User Create(
    string primitiveUsername,
    string primitivePasswordHash,
    string displayName
  ) {
    var id = UserId.Create(Uid.Create());
    var username = Username.Create(primitiveUsername);
    var passwordHash = PasswordHash.Create(primitivePasswordHash);

    return new User(id, username, passwordHash, Role.Shopper,
      DisplayName.Create(displayName));
  }

  public static User Rehydrate(UserPrimitives primitives) {
    ArgumentNullException.ThrowIfNull(primitives);

    return new User(
      new UserId(primitives.Id),
      new Username(primitives.Username),
      new PasswordHash(primitives.PasswordHash),
      (Role)primitives.Role,
      new DisplayName(primitives.DisplayName));
  }

  public void ChangeDisplayName(string displayName) {
    _displayName = DisplayName.Create(displayName);
  }

  public bool HasDisplayName(string displayName) =>
    string.Equals(_displayName.Value, displayName, StringComparison.Ordinal);

  public UserPrimitives ToPrimitives() {
    return new UserPrimitives(
      Id.Value, Username.Value, PasswordHash.Value, (int)Role, _displayName.Value);
  }

}

public sealed record UserPrimitives(
  Guid Id, string Username, string PasswordHash, int Role, string DisplayName);