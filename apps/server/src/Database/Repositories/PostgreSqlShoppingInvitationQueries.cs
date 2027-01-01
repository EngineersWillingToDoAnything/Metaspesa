using Metaspesa.Application.Abstractions.Shopping;
using Metaspesa.Domain.Shopping;
using Microsoft.EntityFrameworkCore;

namespace Metaspesa.Database.Repositories;

internal sealed class PostgreSqlShoppingInvitationQueries(
  MainContext context
) : IShoppingInvitationQueries {
  public Task<ListSharing?> GetSharingAsync(
    Guid ownerId,
    Guid listId,
    DateTimeOffset now,
    CancellationToken cancellationToken
  ) {
    return context.ShoppingLists
      .AsNoTracking()
      .Where(list => list.Id == listId &&
        list.Ownerships.Any(owner => owner.UserUid == ownerId))
      .Select(list => new ListSharing(
        list.Ownerships.OrderBy(owner => owner.Owner.Username)
          .Select(owner => new SharingShopper(owner.Owner.Username, owner.Owner.DisplayName))
          .ToList(),
        context.ShoppingInvitations
          .Where(invite => invite.ListId == list.Id)
          .OrderByDescending(invite => invite.ExpiresAt)
            .ThenBy(invite => invite.Id)
          .Select(invite => new OutgoingInvitation(
            invite.Id,
            new SharingShopper(invite.Recipient.Username, invite.Recipient.DisplayName),
            invite.Status == InvitationStatus.Pending && invite.ExpiresAt <= now
              ? InvitationStatus.Expired : invite.Status))
          .ToList()))
      .SingleOrDefaultAsync(cancellationToken);
  }

  public async Task<IReadOnlyList<IncomingInvitation>> GetInboxAsync(
    Guid recipientId, DateTimeOffset now, CancellationToken cancellationToken
  ) {
    return await context.ShoppingInvitations
      .Where(invite => invite.RecipientId == recipientId &&
        invite.Status == InvitationStatus.Pending &&
        invite.ExpiresAt > now)
      .OrderByDescending(invite => invite.ExpiresAt)
        .ThenBy(invite => invite.Id)
      .Select(invite => new IncomingInvitation(
        invite.Id,
        invite.ListId,
        invite.List.Name,
        invite.Sender.Username,
        invite.Seen))
      .ToListAsync(cancellationToken);
  }
}