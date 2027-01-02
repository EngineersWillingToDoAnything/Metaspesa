using Metaspesa.Application.Identity;
using Metaspesa.Application.Markets;
using Metaspesa.Application.Shopping;
using Microsoft.Extensions.DependencyInjection;

namespace Metaspesa.Application;

public static class ApplicationDependencyInjection {
#pragma warning disable CA1034 // Nested types should not be visible
  extension(IServiceCollection services) {
#pragma warning restore CA1034 // Nested types should not be visible
    public IServiceCollection AddApplication() {
      ArgumentNullException.ThrowIfNull(services);

      return services.AddIdentityUseCases()
        .AddMarketUseCases()
        .AddShoppingUseCases();
    }

    private IServiceCollection AddIdentityUseCases() {
      services.AddScoped<RegisterUser.Handler>();
      services.AddScoped<GetShopperProfile.Handler>();
      services.AddScoped<UpdateUserDisplayName.Handler>();
      services.AddScoped<LoginUser.Handler>();

      return services;
    }

    private IServiceCollection AddMarketUseCases() {
      services.AddScoped<CreateMarket.Handler>();
      services.AddScoped<CreateBrand.Handler>();
      services.AddScoped<GetMarketProducts.Handler>();
      services.AddScoped<GetMarkets.Handler>();
      services.AddScoped<ScrapeMarketProducts.Handler>();
      services.AddScoped<ReplayFailedObservations.Handler>();

      return services;
    }

    private IServiceCollection AddShoppingUseCases() {
      services.AddScoped<GetShoppingList.Handler>();
      services.AddScoped<GetShoppingListSummaries.Handler>();
      services.AddScoped<GetShoppingListSharing.Handler>();
      services.AddScoped<InviteShopper.Handler>();
      services.AddScoped<GetShoppingInvitations.Handler>();
      services.AddScoped<MarkShoppingInvitationsSeen.Handler>();
      services.AddScoped<AcceptShoppingInvitation.Handler>();
      services.AddScoped<DeclineShoppingInvitation.Handler>();
      services.AddScoped<CreateShoppingListInvitation.Handler>();
      services.AddScoped<GrantShoppingListOwnership.Handler>();
      services.AddScoped<ResolveOtherShoppingInvitations.Handler>();

      services.AddScoped<CreateShoppingList.Handler>();
      services.AddScoped<AddItemsToList.Handler>();
      services.AddScoped<UpdateItem.Handler>();
      services.AddScoped<UpdateShoppingList.Handler>();
      services.AddScoped<RemoveItem.Handler>();

      services.AddScoped<CheckoutShoppingList.Handler>();
      services.AddScoped<CreatePurchase.Handler>();
      return services;
    }
  }
}