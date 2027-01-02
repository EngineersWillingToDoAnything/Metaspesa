using Metaspesa.Domain.SharedKernel;

namespace Metaspesa.Domain.Shopping.Events;

public sealed record ShoppingListInvitationAccepted(
  Guid ListId, Guid RecipientId, DateTimeOffset AcceptedAt
) : IDomainEvent;