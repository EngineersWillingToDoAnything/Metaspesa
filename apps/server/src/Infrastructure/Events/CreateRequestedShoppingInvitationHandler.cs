using Metaspesa.Application.Abstractions.Core;
using Metaspesa.Application.Shopping;
using Metaspesa.Domain.SharedKernel;
using Metaspesa.Domain.Shopping.Events;

namespace Metaspesa.Infrastructure.Events;

internal sealed class CreateRequestedShoppingInvitationHandler(
  CreateShoppingListInvitation.Handler handler
) : IDomainEventHandler {
  public bool CanHandle(IDomainEvent domainEvent) =>
    domainEvent is ShoppingListInvitationRequested;

  public Task HandleAsync(
    IDomainEvent domainEvent, CancellationToken cancellationToken = default
  ) {
    if (domainEvent is not ShoppingListInvitationRequested invitation) {
      throw new ArgumentException("Unsupported domain event.", nameof(domainEvent));
    }

    var command = new CreateShoppingListInvitation.Command(
      invitation.ListId, invitation.SenderId, invitation.RecipientId, invitation.SentAt);
    return handler.Handle(command, cancellationToken);
  }
}