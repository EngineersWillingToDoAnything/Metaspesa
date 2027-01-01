using Metaspesa.Application.Abstractions.Core;
using Metaspesa.Application.Abstractions.Shopping;
using Metaspesa.Domain.Shopping;
using Metaspesa.Domain.Shopping.Errors;

namespace Metaspesa.Application.Shopping;

public static class AcceptShoppingInvitation {
  public record Command(Guid UserUid, Guid InvitationId);

  public sealed class Handler(
    IShoppingListInvitationRepository invitations,
    IDomainEventPublisher publisher,
    TimeProvider timeProvider
  ) : ICommandHandler<Command> {
    public async Task Handle(
      Command command, CancellationToken cancellationToken = default
    ) {
      ArgumentNullException.ThrowIfNull(command);
      ShoppingListInvitation invitation = await invitations.GetAsync(
        command.InvitationId, cancellationToken)
        ?? throw new ShoppingListInvitationNotFoundException();

      invitation.Accept(command.UserUid, timeProvider.GetUtcNow());
      await invitations.SaveAsync(invitation, cancellationToken);
      await publisher.PublishAsync(invitation.FlushDomainEvents(), CancellationToken.None);
    }
  }
}