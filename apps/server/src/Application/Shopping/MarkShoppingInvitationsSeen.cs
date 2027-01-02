using Metaspesa.Application.Abstractions.Core;
using Metaspesa.Application.Abstractions.Shopping;
using Metaspesa.Domain.Shopping;
using Metaspesa.Domain.Shopping.Errors;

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

      Guid[] invitationIds = [.. command.InvitationIds.Distinct()];
      IReadOnlyList<ShoppingListInvitation> invitations = await repository.GetAsync(
        invitationIds, cancellationToken);
      if (invitations.Count != invitationIds.Length) {
        throw new ShoppingListInvitationNotFoundException();
      }

      foreach (ShoppingListInvitation invitation in invitations) {
        invitation.MarkSeen(command.UserUid);
      }

      foreach (ShoppingListInvitation invitation in invitations) {
        await repository.SaveAsync(invitation, cancellationToken);
      }
    }
  }
}