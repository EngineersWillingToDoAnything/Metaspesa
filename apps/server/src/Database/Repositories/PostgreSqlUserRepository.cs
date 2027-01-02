using Metaspesa.Application.Abstractions.Users;
using Metaspesa.Database.Entities;
using Metaspesa.Domain.Identity;
using Microsoft.EntityFrameworkCore;

namespace Metaspesa.Database.Repositories;

internal sealed class PostgreSqlUserRepository(
  MainContext context
  ) : IUserRepository {
  public async Task<bool> CheckUsernameExistsAsync(
    string username, CancellationToken cancellationToken = default
  ) {
    string pattern = EscapeUsernamePattern(username.Trim());
    return await context.Users.AnyAsync(
      u => EF.Functions.ILike(u.Username, pattern, @"\"),
      cancellationToken);
  }

  public async Task SaveAsync(
    User user, CancellationToken cancellationToken = default
  ) {
    ArgumentNullException.ThrowIfNull(user);
    UserPrimitives state = user.ToPrimitives();
    Guid roleId = UserRoleIds.FromRole((Role)state.Role);
    await context.Database.ExecuteSqlAsync($"""
      INSERT INTO identity.users (uid, username, display_name, encrypted_password, role_id)
      VALUES ({state.Id}, {state.Username}, {state.DisplayName}, {state.PasswordHash}, {roleId})
      ON CONFLICT (uid) DO UPDATE SET
        display_name = EXCLUDED.display_name;
      """, cancellationToken);
  }

  public async Task<User?> GetUserByUsernameAsync(
    string username, CancellationToken cancellationToken = default
  ) {
    string pattern = EscapeUsernamePattern(username.Trim());
    UserDbEntity? entity = await context.Users
      .AsNoTracking()
      .Include(u => u.Role)
      .FirstOrDefaultAsync(
        u => EF.Functions.ILike(u.Username, pattern, @"\"), cancellationToken);

    return Rehydrate(entity);
  }

  public async Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken) {
    UserDbEntity? entity = await context.Users
      .AsNoTracking()
      .Include(user => user.Role)
      .SingleOrDefaultAsync(user => user.Uid == id, cancellationToken);

    return Rehydrate(entity);
  }

  public Task<ShopperProfile?> GetProfileAsync(Guid id, CancellationToken cancellationToken) =>
    context.Users
      .Where(user => user.Uid == id)
      .Select(user => new ShopperProfile(user.Uid, user.Username, user.DisplayName))
      .SingleOrDefaultAsync(cancellationToken);

  private static User? Rehydrate(UserDbEntity? entity) =>
    entity is not null && Enum.TryParse(entity.Role.Name, out Role role)
      ? User.Rehydrate(new UserPrimitives(
        entity.Uid, entity.Username, entity.EncryptedPassword, (int)role, entity.DisplayName))
      : null;

  private static string EscapeUsernamePattern(string username) =>
    username.Replace(@"\", @"\\", StringComparison.Ordinal)
      .Replace("%", @"\%", StringComparison.Ordinal)
      .Replace("_", @"\_", StringComparison.Ordinal);
}