using Metaspesa.Application.Abstractions.Core;
using Metaspesa.Application.Abstractions.Shopping;
using Metaspesa.Domain.Shopping;

namespace Metaspesa.Application.Shopping;

public static class CreateShoppingList {
  public record Command(CreateShoppingListParams Details);

  public class Handler(
    IShoppingListRepository repository
  ) : ICommandHandler<Command, Guid> {
    public async Task<Guid> Handle(
      Command command, CancellationToken cancellationToken = default
    ) {
      ArgumentNullException.ThrowIfNull(command);

      var shoppingList = ShoppingList.Create(command.Details);
      await repository.SaveAsync(shoppingList, cancellationToken);

      return shoppingList.Id.Value;
    }
  }
}