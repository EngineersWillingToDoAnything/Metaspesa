using Metaspesa.Application.Abstractions.Core;
using Metaspesa.Application.Abstractions.Shopping;

namespace Metaspesa.Application.Shopping;

public static class GetShoppingInvitations {
  public record Query(Guid UserUid);

  public sealed class Handler(
    IShoppingInvitationQueries invitations,
    TimeProvider timeProvider
  ) : IQueryHandler<Query, IReadOnlyList<IncomingInvitation>> {
    public Task<IReadOnlyList<IncomingInvitation>> Handle(
      Query query, CancellationToken cancellationToken = default
    ) {
      ArgumentNullException.ThrowIfNull(query);
      return invitations.GetInboxAsync(
        query.UserUid, timeProvider.GetUtcNow(), cancellationToken);
    }
  }
}