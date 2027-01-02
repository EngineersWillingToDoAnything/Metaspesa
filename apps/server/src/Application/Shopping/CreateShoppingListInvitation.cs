using Metaspesa.Application.Abstractions.Core;
using Metaspesa.Application.Abstractions.Shopping;
using Metaspesa.Domain.Shopping;

namespace Metaspesa.Application.Shopping;

public static class CreateShoppingListInvitation {
  public record Command(
    Guid ListId, Guid SenderId, Guid RecipientId, DateTimeOffset SentAt);

  public sealed class Handler(
    IShoppingListInvitationRepository invitations
  ) : ICommandHandler<Command> {
    public Task Handle(Command command, CancellationToken cancellationToken = default) {
      ArgumentNullException.ThrowIfNull(command);

      var invitation = ShoppingListInvitation.Create(
        command.ListId, command.SenderId, command.RecipientId, command.SentAt);
      return invitations.SaveAsync(invitation, cancellationToken);
    }
  }
}