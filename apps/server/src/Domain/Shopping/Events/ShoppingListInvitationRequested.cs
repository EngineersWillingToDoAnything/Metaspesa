using Metaspesa.Domain.SharedKernel;

namespace Metaspesa.Domain.Shopping.Events;

public sealed record ShoppingListInvitationRequested(
  Guid ListId, Guid SenderId, Guid RecipientId, DateTimeOffset SentAt
) : IDomainEvent;