using Metaspesa.Application.Abstractions.Core;
using Metaspesa.Application.Shopping;
using Metaspesa.Domain.SharedKernel;
using Metaspesa.Domain.Shopping.Events;

namespace Metaspesa.Infrastructure.Events;

internal sealed class ResolveOtherShoppingInvitationsHandler(
  ResolveOtherShoppingInvitations.Handler handler
) : IDomainEventHandler {
  public bool CanHandle(IDomainEvent domainEvent) =>
    domainEvent is ShoppingListInvitationAccepted;

  public Task HandleAsync(
    IDomainEvent domainEvent, CancellationToken cancellationToken = default
  ) {
    if (domainEvent is not ShoppingListInvitationAccepted invitation) {
      throw new ArgumentException("Unsupported domain event.", nameof(domainEvent));
    }

    var command = new ResolveOtherShoppingInvitations.Command(
      invitation.ListId,
      invitation.RecipientId,
      invitation.AcceptedAt);
    return handler.Handle(command, cancellationToken);
  }
}