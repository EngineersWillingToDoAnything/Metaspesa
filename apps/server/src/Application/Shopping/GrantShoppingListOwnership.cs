using Metaspesa.Application.Abstractions.Core;
using Metaspesa.Application.Abstractions.Shopping;
using Metaspesa.Domain.Shopping;
using Metaspesa.Domain.Shopping.Errors;

namespace Metaspesa.Application.Shopping;

public static class GrantShoppingListOwnership {
  public record Command(Guid ListId, Guid RecipientId);

  public sealed class Handler(
    IShoppingListRepository repository
  ) : ICommandHandler<Command> {
    public async Task Handle(
      Command command, CancellationToken cancellationToken = default
    ) {
      ArgumentNullException.ThrowIfNull(command);

      ShoppingList list = await repository.GetAsync(command.ListId, cancellationToken)
        ?? throw new ShoppingListNotFoundException();
      list.GrantOwnership(command.RecipientId);
      await repository.SaveAsync(list, cancellationToken);
    }
  }
}