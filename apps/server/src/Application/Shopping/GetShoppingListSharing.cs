using Metaspesa.Application.Abstractions.Core;
using Metaspesa.Application.Abstractions.Shopping;
using Metaspesa.Domain.Shopping.Errors;

namespace Metaspesa.Application.Shopping;

public static class GetShoppingListSharing {
  public record Query(Guid UserUid, Guid ShoppingListId);

  public sealed class Handler(
    IShoppingInvitationQueries invitations,
    TimeProvider timeProvider
  ) : IQueryHandler<Query, ListSharing> {
    public async Task<ListSharing> Handle(
      Query query, CancellationToken cancellationToken = default
    ) {
      ArgumentNullException.ThrowIfNull(query);

      ListSharing? listSharing = await invitations.GetSharingAsync(
        query.UserUid,
        query.ShoppingListId,
        timeProvider.GetUtcNow(),
        cancellationToken);

      return listSharing ?? throw new ShoppingListNotFoundException();
    }
  }
}