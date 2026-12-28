using Metaspesa.Application.Abstractions.Shopping;
using Metaspesa.RestApi.Shopping.GetShoppingLists;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using NSubstitute;
using static Metaspesa.Application.Shopping.GetShoppingListSummaries;
using static Metaspesa.RestApi.UnitTests.Shopping.ShoppingEndpointTestData;

namespace Metaspesa.RestApi.UnitTests.Shopping.GetShoppingLists;

public static class GetShoppingListsEndpointTests {
  [Fact]
  public static async Task List_ReturnsEmptyCollection_WhenShopperOwnsNoLists() {
    IShoppingListRepository repository = Substitute.For<IShoppingListRepository>();
    repository.GetByOwnerAsync(OwnerUid, TestContext.Current.CancellationToken)
      .Returns([]);

    IResult result = await GetShoppingListsEndpoint.ListAsync(
      ShopperContext(), new Handler(repository),
      TestContext.Current.CancellationToken);

    Assert.Empty(Assert.IsType<Ok<ShoppingListCollectionResponse>>(result)
      .Value!.Items);
  }

  [Fact]
  public static async Task List_ReturnsListNamesAndIds() {
    // Arrange
    var namedList = new Response("Weekly", Guid.CreateVersion7());
    var anotherList = new Response("Pantry", Guid.CreateVersion7());
    IShoppingListRepository repository = Substitute.For<IShoppingListRepository>();
    repository.GetByOwnerAsync(OwnerUid,
      TestContext.Current.CancellationToken).Returns([
        namedList,
        anotherList,
      ]);

    // Act
    IResult result = await GetShoppingListsEndpoint.ListAsync(
      ShopperContext(),
      new Handler(repository),
      TestContext.Current.CancellationToken);

    // Assert
    Assert.Equal([
      new ShoppingListSummaryResponse(namedList.Id, "Weekly"),
      new ShoppingListSummaryResponse(anotherList.Id, "Pantry"),
    ], Assert.IsType<Ok<ShoppingListCollectionResponse>>(result).Value!.Items);
  }

  [Fact]
  public static async Task List_RejectsRequestWithoutUserIdClaim() {
    IShoppingListRepository repository = Substitute.For<IShoppingListRepository>();

    Task action() => GetShoppingListsEndpoint.ListAsync(
      new DefaultHttpContext(),
      new Handler(repository),
      TestContext.Current.CancellationToken);

    await Assert.ThrowsAsync<UnauthorizedAccessException>(action);
  }
}