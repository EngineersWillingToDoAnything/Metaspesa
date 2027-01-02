using Metaspesa.Domain.Shopping;

namespace Metaspesa.Application.Abstractions.Shopping;

public interface IShoppingListInvitationRepository {
  Task<ShoppingListInvitation?> GetAsync(
    Guid invitationId, CancellationToken cancellationToken);
  Task<IReadOnlyList<ShoppingListInvitation>> GetAsync(
    Guid[] invitationIds, CancellationToken cancellationToken);
  Task<IReadOnlyList<ShoppingListInvitation>> GetPendingForListAsync(
    Guid recipientId, Guid listId, DateTimeOffset now, CancellationToken cancellationToken);
  Task SaveAsync(ShoppingListInvitation invitation, CancellationToken cancellationToken);
}