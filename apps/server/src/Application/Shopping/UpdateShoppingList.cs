using Metaspesa.Application.Abstractions.Core;
using Metaspesa.Application.Abstractions.Shopping;
using Metaspesa.Domain.Shopping;
using Metaspesa.Domain.Shopping.Errors;

namespace Metaspesa.Application.Shopping;

public static class UpdateShoppingList {
  public record Command(Guid UserUid, Guid ShoppingListId, UpdateShoppingListParams Details);

  public class Handler(
    IShoppingListRepository repository
  ) : ICommandHandler<Command> {
    public async Task Handle(
      Command command, CancellationToken cancellationToken = default
    ) {
      ArgumentNullException.ThrowIfNull(command);

      ShoppingList shoppingList = await repository.GetAsync(
        command.UserUid, command.ShoppingListId, cancellationToken) ??
        throw new ShoppingListNotFoundException();

      if (command.Details is { Name: null, Icon: null, Color: null }) {
        return;
      }

      shoppingList.Update(command.Details);
      await repository.SaveAsync(shoppingList, cancellationToken);
    }
  }
}