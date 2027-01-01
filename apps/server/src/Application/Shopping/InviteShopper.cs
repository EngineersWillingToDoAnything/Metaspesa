using Metaspesa.Application.Abstractions.Core;
using Metaspesa.Application.Abstractions.Shopping;
using Metaspesa.Application.Abstractions.Users;
using Metaspesa.Domain.Identity;
using Metaspesa.Domain.Shopping;
using Metaspesa.Domain.Shopping.Errors;

namespace Metaspesa.Application.Shopping;

public static class InviteShopper {
  public record Command(Guid UserUid, Guid ShoppingListId, string Username);

  public sealed class Handler(
    IShoppingListRepository lists,
    IUserRepository users,
    IDomainEventPublisher publisher,
    TimeProvider timeProvider
  ) : ICommandHandler<Command> {
    public async Task Handle(
      Command command, CancellationToken cancellationToken = default
    ) {
      ArgumentNullException.ThrowIfNull(command);

      ShoppingList list = await lists.GetAsync(
        command.UserUid, command.ShoppingListId, cancellationToken)
        ?? throw new ShoppingListNotFoundException();

      var username = Username.FromMention(command.Username);
      User recipient = await users.GetUserByUsernameAsync(
          username.Value, cancellationToken)
        ?? throw new ShoppingListInvitationRecipientNotFoundException();

      list.Invite(command.UserUid, recipient.Id.Value, timeProvider.GetUtcNow());
      await publisher.PublishAsync(list.FlushDomainEvents(), cancellationToken);
    }
  }
}