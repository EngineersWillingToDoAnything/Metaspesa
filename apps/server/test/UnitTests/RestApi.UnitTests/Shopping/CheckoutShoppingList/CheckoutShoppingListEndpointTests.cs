using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Metaspesa.Application.Abstractions.Core;
using Metaspesa.Application.Abstractions.Shopping;
using Metaspesa.Domain.SharedKernel;
using Metaspesa.Domain.Shopping;
using Metaspesa.Domain.Shopping.Events;
using Metaspesa.RestApi.Shopping.CheckoutShoppingList;
using Microsoft.AspNetCore.Http;
using NSubstitute;
using CheckoutUseCase = Metaspesa.Application.Shopping.CheckoutShoppingList;

namespace Metaspesa.RestApi.UnitTests.Shopping.CheckoutShoppingList;

public class CheckoutShoppingListEndpointTests {
  private readonly FakeHandler handler;

  private sealed class FakeHandler : CheckoutUseCase.Handler {
    private readonly IShoppingListRepository _repository;
    private readonly TimeProvider _clock;
    private readonly ShoppingList _list;
    private Guid? _publishedCheckoutId;

    internal Guid OwnerId { get; } = Guid.CreateVersion7();
    internal Guid ListId => _list.Id.Value;

    public FakeHandler(
      IShoppingListRepository repository, TimeProvider clock, IDomainEventPublisher publisher
    ) : base(repository, clock, publisher) {
      _repository = repository;
      _clock = clock;
      publisher.When(value => value.PublishAsync(
        Arg.Any<IReadOnlyCollection<IDomainEvent>>(), Arg.Any<CancellationToken>()))
        .Do(call => _publishedCheckoutId = call.Arg<IReadOnlyCollection<IDomainEvent>>()
          .OfType<ShoppingListCheckedOut>().Single().CheckoutId);
      _list = ShoppingList.Create(new CreateShoppingListParams(OwnerId, "Weekly", "cart", "green"));
    }

    public void WithHappyPath() {
      _list.AddItems([new AddItemsParams(Guid.CreateVersion7(), 2, true)]);

      _repository.GetAsync(
          OwnerId,
          ListId,
          TestContext.Current.CancellationToken)
        .Returns(_list);

      _clock.GetUtcNow().Returns(new DateTimeOffset(2026, 11, 17, 12, 0, 0, TimeSpan.Zero));
    }

    internal Guid? GetPublishedCheckoutId() => _publishedCheckoutId;
  }

  public CheckoutShoppingListEndpointTests() {
    handler = new FakeHandler(
      Substitute.For<IShoppingListRepository>(),
      Substitute.For<TimeProvider>(),
      Substitute.For<IDomainEventPublisher>());
  }

  [Fact]
  public async Task Checkout_ReturnsAcceptedStatus() {
    handler.WithHappyPath();

    var context = new DefaultHttpContext {
      User = new ClaimsPrincipal(new ClaimsIdentity([
        new Claim(JwtRegisteredClaimNames.Sub, handler.OwnerId.ToString()),
      ])),
    };

    IResult result = await CheckoutShoppingListEndpoint.CheckoutAsync(
      handler.ListId, context, handler, TestContext.Current.CancellationToken);

    int? statusCode = ((IStatusCodeHttpResult)result).StatusCode;
    Assert.Equal(StatusCodes.Status202Accepted, statusCode);
  }

  [Fact]
  public async Task Checkout_ReturnsCheckoutId() {
    handler.WithHappyPath();

    var context = new DefaultHttpContext {
      User = new ClaimsPrincipal(new ClaimsIdentity([
        new Claim(JwtRegisteredClaimNames.Sub, handler.OwnerId.ToString()),
      ])),
    };

    IResult result = await CheckoutShoppingListEndpoint.CheckoutAsync(
      handler.ListId, context, handler, TestContext.Current.CancellationToken);

    CheckoutResponse? body = ((IValueHttpResult<CheckoutResponse>)result).Value;

    Guid? expectedCheckoutId = handler.GetPublishedCheckoutId();
    Assert.Equal(expectedCheckoutId, body!.CheckoutId);
  }
}