using Metaspesa.Application.Abstractions.Shopping;
using Metaspesa.Domain.Shopping;
using Metaspesa.Domain.Shopping.Errors;
using NSubstitute;
using static Metaspesa.Application.Shopping.CreateShoppingList;

namespace Metaspesa.Application.UnitTests.Shopping;

public class CreateShoppingListHandlerTest {
  private readonly IShoppingListRepository _repository;
  private readonly Handler _handler;

  public CreateShoppingListHandlerTest() {
    _repository = Substitute.For<IShoppingListRepository>();

    _handler = new Handler(_repository);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData(" \t ")]
  public async Task Handle_RejectsMissingOrBlankName(string? name) {
    var command = new Command(new CreateShoppingListParams(Guid.CreateVersion7(), name!, "cart", "green"));

    await Assert.ThrowsAsync<InvalidShoppingListNameException>(
      () => _handler.Handle(command, TestContext.Current.CancellationToken));
  }

  [Fact]
  public async Task Handle_CreatesTwoListsWithTheSameName() {
    var command = new Command(new CreateShoppingListParams(Guid.CreateVersion7(), "Weekly", "cart", "green"));

    Guid first = await _handler.Handle(command, TestContext.Current.CancellationToken);
    Guid second = await _handler.Handle(command, TestContext.Current.CancellationToken);

    Assert.NotEqual(first, second);
  }

  [Fact]
  public async Task Handle_SavesShoppingListWithTrimmedName() {
    var command = new Command(new CreateShoppingListParams(Guid.CreateVersion7(), "  Weekly  ", "cart", "green"));

    await _handler.Handle(command, TestContext.Current.CancellationToken);

    await _repository.Received(1).SaveAsync(
      Arg.Is<ShoppingList>(list =>
        list.IsOwnedBy(command.Details.OwnerId) &&
        list.IsNamed("Weekly")),
      TestContext.Current.CancellationToken);
  }

  [Fact]
  public async Task Handle_ReturnsIdFromNewList() {
    var command = new Command(new CreateShoppingListParams(Guid.CreateVersion7(), "Weekly", "cart", "green"));

    Guid id = await _handler.Handle(
      command, TestContext.Current.CancellationToken);

    await _repository.Received(1).SaveAsync(
      Arg.Is<ShoppingList>(list => list.Id.Value == id),
      TestContext.Current.CancellationToken);
  }
}