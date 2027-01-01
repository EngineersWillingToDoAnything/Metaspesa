using Metaspesa.Application.Abstractions.Core;
using Metaspesa.Application.Abstractions.Shopping;
using Metaspesa.Domain.Shopping;

namespace Metaspesa.Application.Shopping;

public static class MarkShoppingInvitationsSeen {
  public record Command(Guid UserUid, IReadOnlyList<Guid> InvitationIds);

  public sealed class Handler(
    IShoppingListInvitationRepository repository
  ) : ICommandHandler<Command> {
    public async Task Handle(
      Command command, CancellationToken cancellationToken = default
    ) {
      ArgumentNullException.ThrowIfNull(command);

      IReadOnlyList<ShoppingListInvitation> invitations = await repository.GetAsync(
        [.. command.InvitationIds], cancellationToken);

      foreach (ShoppingListInvitation invitation in invitations) {
        invitation.MarkSeen(command.UserUid);
        await repository.SaveAsync(invitation, cancellationToken);
      }
    }
  }
}