using Metaspesa.Application.Abstractions.Markets;
using Metaspesa.Application.Abstractions.Shopping;
using Metaspesa.Application.Shopping;
using Metaspesa.Database.Entities;
using Metaspesa.Domain.SharedKernel;
using Metaspesa.Domain.Shopping;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Metaspesa.Database.Repositories;

internal class PostgreSqlShoppingListRepository(
  MainContext context
) : IShoppingListRepository {
  public async Task<IReadOnlyCollection<GetShoppingListSummaries.Response>> GetByOwnerAsync(
    Guid ownerId, CancellationToken cancellationToken
  ) {
    List<GetShoppingListSummaries.Response> entities = await context.ShoppingLists
      .AsNoTracking()
      .Where(list => list.Ownerships.Any(
        ownership => ownership.UserUid == ownerId) &&
        list.DeletedAt == null)
      .OrderBy(list => list.Name)
      .ThenBy(list => list.Id)
      .Select(list => new GetShoppingListSummaries.Response(
        list.Name,
        list.Id,
        list.Icon,
        list.Color,
        list.Items.Count(item => item.DeletedAt == null),
        list.Ownerships
          .Where(ownership => ownership.UserUid != ownerId)
          .Select(ownership => string.IsNullOrWhiteSpace(ownership.Owner.DisplayName)
            ? ownership.Owner.Username
            : ownership.Owner.DisplayName)
          .OrderBy(label => label)
          .ToList()
      ))
      .ToListAsync(cancellationToken);

    return entities;
  }

  public Task<ShoppingList?> GetAsync(
    Guid ownerId, Guid listId, CancellationToken cancellationToken
  ) => LoadAsync(ActiveList(listId).Where(list =>
    list.Ownerships.Any(ownership => ownership.UserUid == ownerId)), cancellationToken);

  public Task<ShoppingList?> GetAsync(Guid listId, CancellationToken cancellationToken) =>
    LoadAsync(context.ShoppingLists.AsNoTracking().Where(list => list.Id == listId), cancellationToken);

  private IQueryable<ShoppingListDbEntity> ActiveList(Guid listId) =>
    context.ShoppingLists.AsNoTracking().Where(list => list.Id == listId && list.DeletedAt == null);

  private static async Task<ShoppingList?> LoadAsync(
    IQueryable<ShoppingListDbEntity> query, CancellationToken cancellationToken
  ) {
    ShoppingListDbEntity? dbEntity = await query
      .Include(list => list.Ownerships)
      .Include(list => list.Items)
      .SingleOrDefaultAsync(cancellationToken);

    return dbEntity?.ToAggregate();
  }

  public async Task SaveAsync(
    ShoppingList shoppingList, CancellationToken cancellationToken
  ) {
    ShoppingListPrimitives state = shoppingList.ToPrimitives();
    Guid[] ownerIds = [.. state.OwnerIds];
    ShoppingItemPrimitives[] items = [.. state.Items];

    var itemIds = new Guid[items.Length];
    var productFormatIds = new Guid[items.Length];
    int[] amounts = new int[items.Length];
    bool[] checkedStates = new bool[items.Length];
    var deletedStates = new DateTime?[items.Length];

    for (int i = 0; i < items.Length; i++) {
      ShoppingItemPrimitives item = items[i];

      itemIds[i] = item.Id;
      productFormatIds[i] = item.ProductFormatId;
      amounts[i] = item.Amount;
      checkedStates[i] = item.IsChecked;
      deletedStates[i] = item.DeletedAt;
    }

    await using IDbContextTransaction transaction = await context.Database.BeginTransactionAsync(cancellationToken);

    await context.Database.ExecuteSqlAsync($"""
      INSERT INTO shopping.shopping_lists (
        id, name, deleted_at, icon, color
      )
      VALUES (
        {state.Id}, {state.Name}, {state.DeletedAt}, {state.Icon}, {state.Color}
      )
      ON CONFLICT (id) DO UPDATE SET
        name = EXCLUDED.name,
        deleted_at = EXCLUDED.deleted_at,
        icon = EXCLUDED.icon,
        color = EXCLUDED.color;

      DELETE FROM shopping.shopping_list_ownerships
      WHERE shopping_list_id = {state.Id};

      INSERT INTO shopping.shopping_list_ownerships (shopping_list_id, user_uid)
      SELECT {state.Id}, owner_id FROM unnest({ownerIds}) AS owners(owner_id);

      DELETE FROM shopping.shopping_items
      WHERE shopping_list_id = {state.Id};

      INSERT INTO shopping.shopping_items (
        id, shopping_list_id, product_format_id, amount, is_checked, deleted_at
      )
      SELECT
        item_id, {state.Id}, product_format_id, amount, is_checked, deleted_at
      FROM unnest(
        {itemIds}, {productFormatIds}, {amounts}, {checkedStates}, {deletedStates}
      ) AS items(item_id, product_format_id, amount, is_checked, deleted_at);
      """, cancellationToken);

    await transaction.CommitAsync(cancellationToken);
  }

  public async Task<GetShoppingList.Response?> GetWithPricesAsync(
    Guid ownerId, Guid shoppingListId, CancellationToken cancellationToken
  ) {
    var projection = await context.ShoppingLists
      .AsNoTracking()
      .Where(list =>
        list.Id == shoppingListId &&
        list.DeletedAt == null &&
        list.Ownerships.Any(ownership => ownership.UserUid == ownerId))
      .Select(list => new {
        list.Id,
        list.Name,
        Items = list.Items
          .Where(item => item.DeletedAt == null)
          .Select(item => new {
            item.Id,
            item.ProductFormatId,
            item.Amount,
            item.IsChecked,
            ProductName = item.ProductFormat.Product.Name,
            BrandName = item.ProductFormat.Product.Brand.Name,
            MarketId = item.ProductFormat.Product.SuperMarket.Id,
            MarketName = item.ProductFormat.Product.SuperMarket.Name,
            MarketLogoUrl = item.ProductFormat.Product.SuperMarket.LogoUrl,
            item.ProductFormat.Quantity,
            UnitOfMeasureCode = item.ProductFormat.UnitOfMeasure,
            item.ProductFormat.ImageUrl,
            Price = item.ProductFormat.PriceSnapshots
              .OrderByDescending(snapshot => snapshot.ObservedOn)
              .ThenByDescending(snapshot => snapshot.Id)
              .Select(snapshot => snapshot.PriceAmount)
              .First(),
          })
          .ToList(),
      })
      .SingleOrDefaultAsync(cancellationToken);

    if (projection is null) {
      return null;
    }

    return new GetShoppingList.Response(
      projection.Id,
      projection.Name,
      [.. projection.Items.Select(item => new GetShoppingList.ResponseItem(
        item.Id,
        item.ProductFormatId,
        item.ProductName,
        item.BrandName,
        new MarketSummary(
          item.MarketId,
          item.MarketName,
          ToUri(item.MarketLogoUrl)),
        item.Amount,
        new GetShoppingList.ResponseItemFormat(
          new Quantity(
            item.Quantity,
            new UnitOfMeasure(item.UnitOfMeasureCode)),
          new Money(item.Price),
          ToUri(item.ImageUrl)),
        item.IsChecked))]);
  }

  private static Uri? ToUri(string? value) =>
    string.IsNullOrWhiteSpace(value)
      ? null
      : new Uri(value, UriKind.Absolute);
}