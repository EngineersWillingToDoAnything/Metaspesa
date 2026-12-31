using Metaspesa.Application.Abstractions.Core;
using Metaspesa.Application.Abstractions.Users;
using Metaspesa.Domain.Identity;
using Metaspesa.Domain.Identity.Errors;

namespace Metaspesa.Application.Identity;

public static class UpdateUserDisplayName {
  public sealed record Command(Guid UserId, string DisplayName);

  public sealed class Handler(
    IUserRepository repository
  ) : ICommandHandler<Command> {
    public async Task Handle(
      Command command, CancellationToken cancellationToken = default
    ) {
      ArgumentNullException.ThrowIfNull(command);
      User shopper = await repository.GetByIdAsync(command.UserId, cancellationToken) ??
        throw new UserDoesNotExistException(command.UserId);

      shopper.ChangeDisplayName(command.DisplayName);
      await repository.SaveAsync(shopper, cancellationToken);
    }
  }
}