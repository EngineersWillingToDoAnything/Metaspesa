using Metaspesa.Application.Abstractions.Shopping;
using Metaspesa.Database.Entities;
using Metaspesa.Domain.Shopping;
using Microsoft.EntityFrameworkCore;

namespace Metaspesa.Database.Repositories;

internal sealed class PostgreSqlShoppingListInvitationRepository(
  MainContext context
) : IShoppingListInvitationRepository {
  public async Task<ShoppingListInvitation?> GetAsync(
    Guid invitationId, CancellationToken cancellationToken
  ) {
    ShoppingListInvitationDbEntity? entity = await context.ShoppingInvitations
      .AsNoTracking()
      .SingleOrDefaultAsync(invitation => invitation.Id == invitationId, cancellationToken);
    return entity?.ToAggregate();
  }

  public async Task<IReadOnlyList<ShoppingListInvitation>> GetAsync(
    Guid[] invitationIds,
    CancellationToken cancellationToken
  ) {
    List<ShoppingListInvitationDbEntity> entities = await context.ShoppingInvitations
      .AsNoTracking()
      .Where(invitation => invitationIds.Contains(invitation.Id))
      .ToListAsync(cancellationToken);
    return [.. entities.Select(invitation => invitation.ToAggregate())];
  }

  public async Task<IReadOnlyList<ShoppingListInvitation>> GetPendingForListAsync(
    Guid recipientId,
    Guid listId,
    DateTimeOffset now,
    CancellationToken cancellationToken
  ) {
    List<ShoppingListInvitationDbEntity> entities = await context.ShoppingInvitations
      .AsNoTracking()
      .Where(invitation => invitation.RecipientId == recipientId &&
        invitation.ListId == listId &&
        invitation.Status == InvitationStatus.Pending &&
        invitation.ExpiresAt > now)
      .ToListAsync(cancellationToken);
    return [.. entities.Select(invitation => invitation.ToAggregate())];
  }

  public async Task SaveAsync(
    ShoppingListInvitation invitation, CancellationToken cancellationToken
  ) {
    ShoppingListInvitationPrimitives state = invitation.ToPrimitives();
    string status = ((InvitationStatus)state.Status).ToString();

    await context.Database.ExecuteSqlAsync($"""
      INSERT INTO shopping.shopping_list_invitations
        (id, list_id, sender_id, recipient_id, expires_at, status, seen)
      VALUES
        ({state.Id}, {state.ListId}, {state.SenderId}, {state.RecipientId},
          {state.ExpiresAt}, {status}, {state.Seen})
      ON CONFLICT (id) DO UPDATE SET status = EXCLUDED.status, seen = EXCLUDED.seen
      """, cancellationToken);
  }
}