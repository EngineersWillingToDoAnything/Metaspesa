using Metaspesa.Domain.Identity;
using Metaspesa.RestApi.Shopping.AcceptShoppingInvitation;
using Metaspesa.RestApi.Shopping.AddShoppingItems;
using Metaspesa.RestApi.Shopping.CheckoutShoppingList;
using Metaspesa.RestApi.Shopping.CreateShoppingList;
using Metaspesa.RestApi.Shopping.DeclineShoppingInvitation;
using Metaspesa.RestApi.Shopping.GetShoppingInvitations;
using Metaspesa.RestApi.Shopping.GetShoppingList;
using Metaspesa.RestApi.Shopping.GetShoppingLists;
using Metaspesa.RestApi.Shopping.GetShoppingListSharing;
using Metaspesa.RestApi.Shopping.InviteShopper;
using Metaspesa.RestApi.Shopping.MarkShoppingInvitationsSeen;
using Metaspesa.RestApi.Shopping.RemoveShoppingItem;
using Metaspesa.RestApi.Shopping.RenameShoppingList;
using Metaspesa.RestApi.Shopping.UpdateShoppingItem;

namespace Metaspesa.RestApi.Shopping;

internal static class ShoppingEndpoints {
  public static IEndpointRouteBuilder MapShoppingEndpoints(
    this IEndpointRouteBuilder endpoints
  ) {
    RouteGroupBuilder shopping = endpoints.MapGroup("/api/v1")
      .WithTags("Shopping")
      .RequireAuthorization(policy => policy
        .RequireAuthenticatedUser()
        .RequireRole(nameof(Role.Shopper), nameof(Role.CatalogAdmin)));
    RouteGroupBuilder lists = shopping.MapGroup("/shopping-lists");
    lists.MapGetShoppingListsEndpoint();
    lists.MapGetShoppingListEndpoint();
    lists.MapCreateShoppingListEndpoint();
    lists.MapRenameShoppingListEndpoint();
    lists.MapAddShoppingItemsEndpoint();
    lists.MapUpdateShoppingItemEndpoint();
    lists.MapRemoveShoppingItemEndpoint();
    lists.MapCheckoutShoppingListEndpoint();
    lists.MapGetShoppingListSharingEndpoint();
    lists.MapInviteShopperEndpoint();

    RouteGroupBuilder inbox = shopping.MapGroup("/shopping-invitations");
    inbox.MapGetShoppingInvitationsEndpoint();
    inbox.MapMarkShoppingInvitationsSeenEndpoint();
    inbox.MapAcceptShoppingInvitationEndpoint();
    inbox.MapDeclineShoppingInvitationEndpoint();
    return endpoints;
  }
}