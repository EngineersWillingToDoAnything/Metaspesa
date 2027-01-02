using Metaspesa.Application.Abstractions.Shopping;
using Metaspesa.Domain.Shopping;
using NSubstitute;
using static Metaspesa.Application.Shopping.UpdateShoppingList;

namespace Metaspesa.Application.UnitTests.Shopping;

public class UpdateShoppingListHandlerTest {
  private readonly IShoppingListRepository _repository;

  private readonly Handler _handler;

  public UpdateShoppingListHandlerTest() {
    _repository = Substitute.For<IShoppingListRepository>();
    _handler = new Handler(_repository);
  }

  [Fact(DisplayName = "Renames aggregate and commits")]
  public async Task Handle_RenamesListAndCommits() {
    var ownerId = Guid.CreateVersion7();
    const string newName = "New Name";

    var expectedList = ShoppingList.Create(new CreateShoppingListParams(ownerId, "Old Name", "cart", "green"));
    _repository.GetAsync(ownerId, expectedList.Id.Value, TestContext.Current.CancellationToken)
      .Returns(expectedList);
    var command = new Command(ownerId, expectedList.Id.Value, new UpdateShoppingListParams(newName, null, null));

    await _handler.Handle(
      command, TestContext.Current.CancellationToken);

    await _repository.Received(1).SaveAsync(
      Arg.Is<ShoppingList>(list => list.Id == expectedList.Id),
      TestContext.Current.CancellationToken);
  }
}