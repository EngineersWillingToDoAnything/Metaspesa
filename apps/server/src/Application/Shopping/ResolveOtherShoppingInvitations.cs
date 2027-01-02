using Metaspesa.Application.Abstractions.Core;
using Metaspesa.Application.Abstractions.Shopping;
using Metaspesa.Domain.Shopping;

namespace Metaspesa.Application.Shopping;

public static class ResolveOtherShoppingInvitations {
  public record Command(
    Guid ListId, Guid RecipientId, DateTimeOffset AcceptedAt);

  public sealed class Handler(
    IShoppingListInvitationRepository repository,
    TimeProvider timeProvider
  ) : ICommandHandler<Command> {
    public async Task Handle(
      Command command, CancellationToken cancellationToken = default
    ) {
      ArgumentNullException.ThrowIfNull(command);

      DateTimeOffset now = timeProvider.GetUtcNow();
      IReadOnlyList<ShoppingListInvitation> pending = await repository.GetPendingForListAsync(
        command.RecipientId, command.ListId, now, cancellationToken);
      foreach (ShoppingListInvitation invitation in pending) {
        invitation.ResolveAfterAcceptance(
          command.ListId,
          command.RecipientId,
          command.AcceptedAt);
        await repository.SaveAsync(invitation, cancellationToken);
      }
    }
  }
}