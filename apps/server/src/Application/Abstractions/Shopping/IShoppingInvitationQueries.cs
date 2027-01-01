using Metaspesa.Domain.Shopping;

namespace Metaspesa.Application.Abstractions.Shopping;

public interface IShoppingInvitationQueries {
  Task<ListSharing?> GetSharingAsync(
    Guid ownerId, Guid listId, DateTimeOffset now, CancellationToken cancellationToken);
  Task<IReadOnlyList<IncomingInvitation>> GetInboxAsync(
    Guid recipientId, DateTimeOffset now, CancellationToken cancellationToken);
}

public sealed record ListSharing(
  IReadOnlyList<SharingShopper> Owners,
  IReadOnlyList<OutgoingInvitation> Invitations
);

public sealed record SharingShopper(string Username, string DisplayName);
public sealed record OutgoingInvitation(
  Guid Id, SharingShopper Recipient, InvitationStatus Status
);
public sealed record IncomingInvitation(
  Guid Id, Guid ListId, string ListName, string SenderUsername, bool Seen
);