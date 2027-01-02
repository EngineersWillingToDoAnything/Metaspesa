using System.Data.Common;
using Metaspesa.Database.Entities;
using Metaspesa.Database.Repositories;
using Metaspesa.Domain.Identity;
using Metaspesa.Domain.Shopping;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Metaspesa.Database.IntegrationTests.Purchasing;

[Collection("Database")]
public class PostgreSqlPurchaseRepositoryTests : IAsyncLifetime {
  private readonly DatabaseFixture _fixture;
  private readonly MainContext _context;
  private readonly PostgreSqlPurchaseRepository _repository;

  public PostgreSqlPurchaseRepositoryTests(DatabaseFixture fixture) {
    _fixture = fixture;
    _context = fixture.CreateContext();
    _repository = new PostgreSqlPurchaseRepository(_context);
  }

  public async ValueTask InitializeAsync() {
    CancellationToken cancellationToken = TestContext.Current.CancellationToken;
    await _fixture.DeleteShoppingProductReferencesAsync(cancellationToken);
    await _context.PriceSnapshots.ExecuteDeleteAsync(cancellationToken);
    await _context.ProductFormats.ExecuteDeleteAsync(cancellationToken);
    await _context.Products.ExecuteDeleteAsync(cancellationToken);
    await _context.ProductBrands.ExecuteDeleteAsync(cancellationToken);
    await _context.SuperMarkets.ExecuteDeleteAsync(cancellationToken);
    if (!await _context.UserRoles.AnyAsync(
      role => role.Id == UserRoleIds.Shopper, cancellationToken)) {
      _context.UserRoles.Add(new UserRoleDbEntity {
        Id = UserRoleIds.Shopper, Name = nameof(Role.Shopper),
        Description = "Regular user who manages shopping lists",
      });
      await _context.SaveChangesAsync(cancellationToken);
    }
  }

  public async ValueTask DisposeAsync() {
    await _context.DisposeAsync();
    GC.SuppressFinalize(this);
  }

  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public async Task SaveAsync_ConcurrentSameIdPreservesFirstPurchase(bool differentPayload) {
    (Guid firstSnapshot, Guid secondSnapshot, Guid buyerId, Guid listId) = await SeedPurchaseReferencesAsync();
    var purchasedAt = new DateTime(2026, 8, 19, 12, 0, 0, DateTimeKind.Utc);
    var purchase = Purchase.Create(new CreatePurchaseParams(
      Guid.CreateVersion7(), buyerId, listId, purchasedAt,
      [new CreatePurchaseItem(firstSnapshot, 2)]));
    var duplicate = Purchase.Create(new CreatePurchaseParams(
      purchase.Id.Value, buyerId, listId,
      differentPayload ? purchasedAt.AddHours(1) : purchasedAt,
      [new CreatePurchaseItem(differentPayload ? secondSnapshot : firstSnapshot,
        differentPayload ? 9 : 2)]));
    var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var firstGate = new SaveCommandInterceptor(release.Task);
    var secondGate = new SaveCommandInterceptor(Task.CompletedTask);
    await using MainContext firstContext = _fixture.CreateContext(firstGate);
    await using MainContext secondContext = _fixture.CreateContext(secondGate);
    var firstRepository = new PostgreSqlPurchaseRepository(firstContext);
    var secondRepository = new PostgreSqlPurchaseRepository(secondContext);
    Task firstSave = firstRepository.SaveAsync(purchase, TestContext.Current.CancellationToken);
    Task secondSave = Task.CompletedTask;
    try {
      await firstGate.Written.Task.WaitAsync(TimeSpan.FromSeconds(10),
        TestContext.Current.CancellationToken);
      secondSave = secondRepository.SaveAsync(duplicate, TestContext.Current.CancellationToken);
      await secondGate.Started.Task.WaitAsync(TimeSpan.FromSeconds(10),
        TestContext.Current.CancellationToken);
    } finally {
      release.TrySetResult();
      await Task.WhenAll(firstSave, secondSave);
    }

    PurchaseDbEntity actual = await _context.Purchases.AsNoTracking()
      .Include(row => row.Items).SingleAsync(TestContext.Current.CancellationToken);
    Assert.Equal(
      (purchase.Id.Value, purchasedAt, firstSnapshot, 2),
      (actual.Id, actual.PurchasedAt,
        actual.Items.Single().PriceSnapshotId, actual.Items.Single().Amount));
  }

  [Fact]
  public async Task SaveAsync_RollsBackAllLines_WhenNewPurchaseHasMissingSnapshot() {
    (Guid firstSnapshot, _, Guid buyerId, Guid listId) = await SeedPurchaseReferencesAsync();
    var purchase = Purchase.Create(new CreatePurchaseParams(
      Guid.CreateVersion7(), buyerId, listId,
      new DateTime(2026, 8, 19, 12, 0, 0, DateTimeKind.Utc),
      [new CreatePurchaseItem(firstSnapshot, 2),
       new CreatePurchaseItem(Guid.CreateVersion7(), 3)]));

    _ = await Record.ExceptionAsync(() =>
      _repository.SaveAsync(purchase, TestContext.Current.CancellationToken));

    Assert.Empty(await _context.PurchaseItems.AsNoTracking()
      .ToArrayAsync(TestContext.Current.CancellationToken));
  }

  private async Task<(Guid FirstSnapshot, Guid SecondSnapshot, Guid BuyerId, Guid ListId)> SeedPurchaseReferencesAsync() {
    var buyer = User.Create($"buyer_{Guid.CreateVersion7():N}", "hashed", "Shopper");
    var userRepository = new PostgreSqlUserRepository(_context);
    await userRepository.SaveAsync(buyer, TestContext.Current.CancellationToken);

    var list = ShoppingList.Create(new CreateShoppingListParams(buyer.Id.Value, "Weekly", "cart", "green"));
    var listRepository = new PostgreSqlShoppingListRepository(_context);
    await listRepository.SaveAsync(list, TestContext.Current.CancellationToken);

    var format = new ProductFormatDbEntity {
      Id = Guid.CreateVersion7(), Quantity = 1, ImageUrl = string.Empty,
      UnitOfMeasure = "unit",
      Product = new ProductDbEntity {
        Id = Guid.CreateVersion7(), Name = "Milk",
        Brand = new BrandDbEntity {
          Id = Guid.CreateVersion7(), Name = $"Brand {Guid.CreateVersion7()}",
        },
        SuperMarket = new MarketDbEntity {
          Id = Guid.CreateVersion7(), Name = $"Market {Guid.CreateVersion7()}",
        },
      },
    };
    var first = new PriceSnapshotDbEntity {
      Id = Guid.CreateVersion7(), ProductFormat = format, PriceAmount = 1m,
      ObservedOn = new DateOnly(2026, 8, 18),
    };
    var second = new PriceSnapshotDbEntity {
      Id = Guid.CreateVersion7(), ProductFormat = format, PriceAmount = 2m,
      ObservedOn = new DateOnly(2026, 8, 19),
    };
    _context.PriceSnapshots.AddRange(first, second);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    return (first.Id, second.Id, buyer.Id.Value, list.Id.Value);
  }

  private sealed class SaveCommandInterceptor(Task release) : DbCommandInterceptor {
    internal TaskCompletionSource Started { get; } =
      new(TaskCreationOptions.RunContinuationsAsynchronously);
    internal TaskCompletionSource Written { get; } =
      new(TaskCreationOptions.RunContinuationsAsynchronously);

    public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
      DbCommand command, CommandEventData eventData, InterceptionResult<int> result,
      CancellationToken cancellationToken = default
    ) {
      Started.TrySetResult();
      return ValueTask.FromResult(result);
    }

    public override async ValueTask<int> NonQueryExecutedAsync(
      DbCommand command, CommandExecutedEventData eventData, int result,
      CancellationToken cancellationToken = default
    ) {
      Written.TrySetResult();
      await release.WaitAsync(cancellationToken);
      return result;
    }
  }

  [Fact]
  public async Task SaveAsync_PersistsPurchaseId() {
    var buyerId = Guid.CreateVersion7();
    var listId = Guid.CreateVersion7();
    var purchasedAt = new DateTime(2026, 8, 19, 12, 0, 0, DateTimeKind.Utc);
    _context.Users.Add(new UserDbEntity {
      DisplayName = "Shopper",
      Uid = buyerId, Username = buyerId.ToString(), EncryptedPassword = "x",
      RoleId = UserRoleIds.Shopper,
    });
    _context.ShoppingLists.Add(new ShoppingListDbEntity {
      Icon = "cart",
      Color = "green",
      Id = listId, Name = "Weekly",
      Ownerships = [new ShoppingListOwnershipDbEntity { UserUid = buyerId }],
    });
    var snapshots = new List<PriceSnapshotDbEntity>();
    foreach (string name in new[] { "Milk", "Bread" }) {
      var snapshot = new PriceSnapshotDbEntity {
        Id = Guid.CreateVersion7(), PriceAmount = 1.25m,
        ObservedOn = DateOnly.FromDateTime(purchasedAt.AddDays(-1)),
        ProductFormat = new ProductFormatDbEntity {
          Id = Guid.CreateVersion7(), Quantity = 1, ImageUrl = string.Empty,
          UnitOfMeasure = "unit",
          Product = new ProductDbEntity {
            Id = Guid.CreateVersion7(), Name = name,
            Brand = new BrandDbEntity {
              Id = Guid.CreateVersion7(), Name = $"Brand {Guid.CreateVersion7()}",
            },
            SuperMarket = new MarketDbEntity {
              Id = Guid.CreateVersion7(), Name = $"Market {Guid.CreateVersion7()}",
            },
          },
        },
      };
      snapshots.Add(snapshot);
      _context.PriceSnapshots.Add(snapshot);
    }
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var purchase = Purchase.Create(new CreatePurchaseParams(
      Guid.CreateVersion7(), buyerId, listId, purchasedAt, [
        new CreatePurchaseItem(snapshots[0].Id, 2),
        new CreatePurchaseItem(snapshots[1].Id, 3),
      ]));

    await _repository.SaveAsync(purchase, TestContext.Current.CancellationToken);

    PurchaseDbEntity entity = await _context.Purchases.AsNoTracking()
      .SingleAsync(TestContext.Current.CancellationToken);
    Assert.Equal(purchase.Id.Value, entity.Id);
  }

  [Fact]
  public async Task SaveAsync_PersistsBuyerId() {
    var buyerId = Guid.CreateVersion7();
    var listId = Guid.CreateVersion7();
    var purchasedAt = new DateTime(2026, 8, 19, 12, 0, 0, DateTimeKind.Utc);
    _context.Users.Add(new UserDbEntity {
      DisplayName = "Shopper",
      Uid = buyerId, Username = buyerId.ToString(), EncryptedPassword = "x",
      RoleId = UserRoleIds.Shopper,
    });
    _context.ShoppingLists.Add(new ShoppingListDbEntity {
      Icon = "cart",
      Color = "green",
      Id = listId, Name = "Weekly",
      Ownerships = [new ShoppingListOwnershipDbEntity { UserUid = buyerId }],
    });
    var snapshots = new List<PriceSnapshotDbEntity>();
    foreach (string name in new[] { "Milk", "Bread" }) {
      var snapshot = new PriceSnapshotDbEntity {
        Id = Guid.CreateVersion7(), PriceAmount = 1.25m,
        ObservedOn = DateOnly.FromDateTime(purchasedAt.AddDays(-1)),
        ProductFormat = new ProductFormatDbEntity {
          Id = Guid.CreateVersion7(), Quantity = 1, ImageUrl = string.Empty,
          UnitOfMeasure = "unit",
          Product = new ProductDbEntity {
            Id = Guid.CreateVersion7(), Name = name,
            Brand = new BrandDbEntity {
              Id = Guid.CreateVersion7(), Name = $"Brand {Guid.CreateVersion7()}",
            },
            SuperMarket = new MarketDbEntity {
              Id = Guid.CreateVersion7(), Name = $"Market {Guid.CreateVersion7()}",
            },
          },
        },
      };
      snapshots.Add(snapshot);
      _context.PriceSnapshots.Add(snapshot);
    }
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var purchase = Purchase.Create(new CreatePurchaseParams(
      Guid.CreateVersion7(), buyerId, listId, purchasedAt, [
        new CreatePurchaseItem(snapshots[0].Id, 2),
        new CreatePurchaseItem(snapshots[1].Id, 3),
      ]));

    await _repository.SaveAsync(purchase, TestContext.Current.CancellationToken);

    PurchaseDbEntity entity = await _context.Purchases.AsNoTracking()
      .SingleAsync(TestContext.Current.CancellationToken);
    Assert.Equal(buyerId, entity.UserUid);
  }

  [Fact]
  public async Task SaveAsync_PersistsListId() {
    var buyerId = Guid.CreateVersion7();
    var listId = Guid.CreateVersion7();
    var purchasedAt = new DateTime(2026, 8, 19, 12, 0, 0, DateTimeKind.Utc);
    _context.Users.Add(new UserDbEntity {
      DisplayName = "Shopper",
      Uid = buyerId, Username = buyerId.ToString(), EncryptedPassword = "x",
      RoleId = UserRoleIds.Shopper,
    });
    _context.ShoppingLists.Add(new ShoppingListDbEntity {
      Icon = "cart",
      Color = "green",
      Id = listId, Name = "Weekly",
      Ownerships = [new ShoppingListOwnershipDbEntity { UserUid = buyerId }],
    });
    var snapshots = new List<PriceSnapshotDbEntity>();
    foreach (string name in new[] { "Milk", "Bread" }) {
      var snapshot = new PriceSnapshotDbEntity {
        Id = Guid.CreateVersion7(), PriceAmount = 1.25m,
        ObservedOn = DateOnly.FromDateTime(purchasedAt.AddDays(-1)),
        ProductFormat = new ProductFormatDbEntity {
          Id = Guid.CreateVersion7(), Quantity = 1, ImageUrl = string.Empty,
          UnitOfMeasure = "unit",
          Product = new ProductDbEntity {
            Id = Guid.CreateVersion7(), Name = name,
            Brand = new BrandDbEntity {
              Id = Guid.CreateVersion7(), Name = $"Brand {Guid.CreateVersion7()}",
            },
            SuperMarket = new MarketDbEntity {
              Id = Guid.CreateVersion7(), Name = $"Market {Guid.CreateVersion7()}",
            },
          },
        },
      };
      snapshots.Add(snapshot);
      _context.PriceSnapshots.Add(snapshot);
    }
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var purchase = Purchase.Create(new CreatePurchaseParams(
      Guid.CreateVersion7(), buyerId, listId, purchasedAt, [
        new CreatePurchaseItem(snapshots[0].Id, 2),
        new CreatePurchaseItem(snapshots[1].Id, 3),
      ]));

    await _repository.SaveAsync(purchase, TestContext.Current.CancellationToken);

    PurchaseDbEntity entity = await _context.Purchases.AsNoTracking()
      .SingleAsync(TestContext.Current.CancellationToken);
    Assert.Equal(listId, entity.ShoppingListId);
  }

  [Fact]
  public async Task SaveAsync_PersistsTimestamp() {
    var buyerId = Guid.CreateVersion7();
    var listId = Guid.CreateVersion7();
    var purchasedAt = new DateTime(2026, 8, 19, 12, 0, 0, DateTimeKind.Utc);
    _context.Users.Add(new UserDbEntity {
      DisplayName = "Shopper",
      Uid = buyerId, Username = buyerId.ToString(), EncryptedPassword = "x",
      RoleId = UserRoleIds.Shopper,
    });
    _context.ShoppingLists.Add(new ShoppingListDbEntity {
      Icon = "cart",
      Color = "green",
      Id = listId, Name = "Weekly",
      Ownerships = [new ShoppingListOwnershipDbEntity { UserUid = buyerId }],
    });
    var snapshots = new List<PriceSnapshotDbEntity>();
    foreach (string name in new[] { "Milk", "Bread" }) {
      var snapshot = new PriceSnapshotDbEntity {
        Id = Guid.CreateVersion7(), PriceAmount = 1.25m,
        ObservedOn = DateOnly.FromDateTime(purchasedAt.AddDays(-1)),
        ProductFormat = new ProductFormatDbEntity {
          Id = Guid.CreateVersion7(), Quantity = 1, ImageUrl = string.Empty,
          UnitOfMeasure = "unit",
          Product = new ProductDbEntity {
            Id = Guid.CreateVersion7(), Name = name,
            Brand = new BrandDbEntity {
              Id = Guid.CreateVersion7(), Name = $"Brand {Guid.CreateVersion7()}",
            },
            SuperMarket = new MarketDbEntity {
              Id = Guid.CreateVersion7(), Name = $"Market {Guid.CreateVersion7()}",
            },
          },
        },
      };
      snapshots.Add(snapshot);
      _context.PriceSnapshots.Add(snapshot);
    }
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var purchase = Purchase.Create(new CreatePurchaseParams(
      Guid.CreateVersion7(), buyerId, listId, purchasedAt, [
        new CreatePurchaseItem(snapshots[0].Id, 2),
        new CreatePurchaseItem(snapshots[1].Id, 3),
      ]));

    await _repository.SaveAsync(purchase, TestContext.Current.CancellationToken);

    PurchaseDbEntity entity = await _context.Purchases.AsNoTracking()
      .SingleAsync(TestContext.Current.CancellationToken);
    Assert.Equal(purchasedAt, entity.PurchasedAt);
  }

  [Fact]
  public async Task SaveAsync_PersistsDistinctNonemptyItemIds() {
    var buyerId = Guid.CreateVersion7();
    var listId = Guid.CreateVersion7();
    var purchasedAt = new DateTime(2026, 8, 19, 12, 0, 0, DateTimeKind.Utc);
    _context.Users.Add(new UserDbEntity {
      DisplayName = "Shopper",
      Uid = buyerId, Username = buyerId.ToString(), EncryptedPassword = "x",
      RoleId = UserRoleIds.Shopper,
    });
    _context.ShoppingLists.Add(new ShoppingListDbEntity {
      Icon = "cart",
      Color = "green",
      Id = listId, Name = "Weekly",
      Ownerships = [new ShoppingListOwnershipDbEntity { UserUid = buyerId }],
    });
    var snapshots = new List<PriceSnapshotDbEntity>();
    foreach (string name in new[] { "Milk", "Bread" }) {
      var snapshot = new PriceSnapshotDbEntity {
        Id = Guid.CreateVersion7(), PriceAmount = 1.25m,
        ObservedOn = DateOnly.FromDateTime(purchasedAt.AddDays(-1)),
        ProductFormat = new ProductFormatDbEntity {
          Id = Guid.CreateVersion7(), Quantity = 1, ImageUrl = string.Empty,
          UnitOfMeasure = "unit",
          Product = new ProductDbEntity {
            Id = Guid.CreateVersion7(), Name = name,
            Brand = new BrandDbEntity {
              Id = Guid.CreateVersion7(), Name = $"Brand {Guid.CreateVersion7()}",
            },
            SuperMarket = new MarketDbEntity {
              Id = Guid.CreateVersion7(), Name = $"Market {Guid.CreateVersion7()}",
            },
          },
        },
      };
      snapshots.Add(snapshot);
      _context.PriceSnapshots.Add(snapshot);
    }
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var purchase = Purchase.Create(new CreatePurchaseParams(
      Guid.CreateVersion7(), buyerId, listId, purchasedAt, [
        new CreatePurchaseItem(snapshots[0].Id, 2),
        new CreatePurchaseItem(snapshots[1].Id, 3),
      ]));

    await _repository.SaveAsync(purchase, TestContext.Current.CancellationToken);

    Guid[] actual = await _context.PurchaseItems.AsNoTracking()
      .Select(item => item.Id).ToArrayAsync(TestContext.Current.CancellationToken);
    Assert.Equal(2, actual.Where(id => id != Guid.Empty).Distinct().Count());
  }

  [Fact]
  public async Task SaveAsync_PersistsItemSnapshots() {
    var buyerId = Guid.CreateVersion7();
    var listId = Guid.CreateVersion7();
    var purchasedAt = new DateTime(2026, 8, 19, 12, 0, 0, DateTimeKind.Utc);
    _context.Users.Add(new UserDbEntity {
      DisplayName = "Shopper",
      Uid = buyerId, Username = buyerId.ToString(), EncryptedPassword = "x",
      RoleId = UserRoleIds.Shopper,
    });
    _context.ShoppingLists.Add(new ShoppingListDbEntity {
      Icon = "cart",
      Color = "green",
      Id = listId, Name = "Weekly",
      Ownerships = [new ShoppingListOwnershipDbEntity { UserUid = buyerId }],
    });
    var snapshots = new List<PriceSnapshotDbEntity>();
    foreach (string name in new[] { "Milk", "Bread" }) {
      var snapshot = new PriceSnapshotDbEntity {
        Id = Guid.CreateVersion7(), PriceAmount = 1.25m,
        ObservedOn = DateOnly.FromDateTime(purchasedAt.AddDays(-1)),
        ProductFormat = new ProductFormatDbEntity {
          Id = Guid.CreateVersion7(), Quantity = 1, ImageUrl = string.Empty,
          UnitOfMeasure = "unit",
          Product = new ProductDbEntity {
            Id = Guid.CreateVersion7(), Name = name,
            Brand = new BrandDbEntity {
              Id = Guid.CreateVersion7(), Name = $"Brand {Guid.CreateVersion7()}",
            },
            SuperMarket = new MarketDbEntity {
              Id = Guid.CreateVersion7(), Name = $"Market {Guid.CreateVersion7()}",
            },
          },
        },
      };
      snapshots.Add(snapshot);
      _context.PriceSnapshots.Add(snapshot);
    }
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var purchase = Purchase.Create(new CreatePurchaseParams(
      Guid.CreateVersion7(), buyerId, listId, purchasedAt, [
        new CreatePurchaseItem(snapshots[0].Id, 2),
        new CreatePurchaseItem(snapshots[1].Id, 3),
      ]));

    await _repository.SaveAsync(purchase, TestContext.Current.CancellationToken);

    Guid[] actual = await _context.PurchaseItems.AsNoTracking()
      .Select(item => item.PriceSnapshotId).ToArrayAsync(TestContext.Current.CancellationToken);
    Assert.Equal(snapshots.Select(snapshot => snapshot.Id).Order(), actual.Order());
  }

  [Fact]
  public async Task SaveAsync_PersistsItemAmounts() {
    var buyerId = Guid.CreateVersion7();
    var listId = Guid.CreateVersion7();
    var purchasedAt = new DateTime(2026, 8, 19, 12, 0, 0, DateTimeKind.Utc);
    _context.Users.Add(new UserDbEntity {
      DisplayName = "Shopper",
      Uid = buyerId, Username = buyerId.ToString(), EncryptedPassword = "x",
      RoleId = UserRoleIds.Shopper,
    });
    _context.ShoppingLists.Add(new ShoppingListDbEntity {
      Icon = "cart",
      Color = "green",
      Id = listId, Name = "Weekly",
      Ownerships = [new ShoppingListOwnershipDbEntity { UserUid = buyerId }],
    });
    var snapshots = new List<PriceSnapshotDbEntity>();
    foreach (string name in new[] { "Milk", "Bread" }) {
      var snapshot = new PriceSnapshotDbEntity {
        Id = Guid.CreateVersion7(), PriceAmount = 1.25m,
        ObservedOn = DateOnly.FromDateTime(purchasedAt.AddDays(-1)),
        ProductFormat = new ProductFormatDbEntity {
          Id = Guid.CreateVersion7(), Quantity = 1, ImageUrl = string.Empty,
          UnitOfMeasure = "unit",
          Product = new ProductDbEntity {
            Id = Guid.CreateVersion7(), Name = name,
            Brand = new BrandDbEntity {
              Id = Guid.CreateVersion7(), Name = $"Brand {Guid.CreateVersion7()}",
            },
            SuperMarket = new MarketDbEntity {
              Id = Guid.CreateVersion7(), Name = $"Market {Guid.CreateVersion7()}",
            },
          },
        },
      };
      snapshots.Add(snapshot);
      _context.PriceSnapshots.Add(snapshot);
    }
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    CreatePurchaseItem[] items = [
      new(snapshots[0].Id, 2),
      new(snapshots[1].Id, 3),
    ];
    var purchase = Purchase.Create(new CreatePurchaseParams(
      Guid.CreateVersion7(), buyerId, listId, purchasedAt, items));

    await _repository.SaveAsync(purchase, TestContext.Current.CancellationToken);

    int[] actual = await _context.PurchaseItems.AsNoTracking()
      .Select(item => item.Amount).ToArrayAsync(TestContext.Current.CancellationToken);
    Assert.Equal(items.Select(item => item.Amount).Order(), actual.Order());
  }

  [Fact]
  public async Task SaveAsync_PreservesExistingRoot() {
    var buyerId = Guid.CreateVersion7();
    var listId = Guid.CreateVersion7();
    var purchasedAt = new DateTime(2026, 8, 19, 12, 0, 0, DateTimeKind.Utc);
    _context.Users.Add(new UserDbEntity {
      DisplayName = "Shopper",
      Uid = buyerId, Username = buyerId.ToString(), EncryptedPassword = "x",
      RoleId = UserRoleIds.Shopper,
    });
    _context.ShoppingLists.Add(new ShoppingListDbEntity {
      Icon = "cart",
      Color = "green",
      Id = listId, Name = "Weekly",
      Ownerships = [new ShoppingListOwnershipDbEntity { UserUid = buyerId }],
    });
    var snapshots = new List<PriceSnapshotDbEntity>();
    foreach (string name in new[] { "Milk", "Bread" }) {
      var snapshot = new PriceSnapshotDbEntity {
        Id = Guid.CreateVersion7(), PriceAmount = 1.25m,
        ObservedOn = DateOnly.FromDateTime(purchasedAt.AddDays(-1)),
        ProductFormat = new ProductFormatDbEntity {
          Id = Guid.CreateVersion7(), Quantity = 1, ImageUrl = string.Empty,
          UnitOfMeasure = "unit",
          Product = new ProductDbEntity {
            Id = Guid.CreateVersion7(), Name = name,
            Brand = new BrandDbEntity {
              Id = Guid.CreateVersion7(), Name = $"Brand {Guid.CreateVersion7()}",
            },
            SuperMarket = new MarketDbEntity {
              Id = Guid.CreateVersion7(), Name = $"Market {Guid.CreateVersion7()}",
            },
          },
        },
      };
      snapshots.Add(snapshot);
      _context.PriceSnapshots.Add(snapshot);
    }
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var original = Purchase.Create(new CreatePurchaseParams(
      Guid.CreateVersion7(), buyerId, listId, purchasedAt, [
        new CreatePurchaseItem(snapshots[0].Id, 2),
        new CreatePurchaseItem(snapshots[1].Id, 3),
      ]));
    await _repository.SaveAsync(original, TestContext.Current.CancellationToken);
    var replacement = Purchase.Create(new CreatePurchaseParams(
      original.Id.Value, buyerId, listId, purchasedAt.AddHours(1), [
        new CreatePurchaseItem(snapshots[0].Id, 2),
        new CreatePurchaseItem(snapshots[1].Id, 3),
      ]));

    await _repository.SaveAsync(replacement, TestContext.Current.CancellationToken);

    DateTime actual = await _context.Purchases.AsNoTracking()
      .Select(purchase => purchase.PurchasedAt)
      .SingleAsync(TestContext.Current.CancellationToken);
    Assert.Equal(purchasedAt, actual);
  }

  [Fact]
  public async Task SaveAsync_PreservesItemsAbsentFromRepeatedSave() {
    var buyerId = Guid.CreateVersion7();
    var listId = Guid.CreateVersion7();
    var purchasedAt = new DateTime(2026, 8, 19, 12, 0, 0, DateTimeKind.Utc);
    _context.Users.Add(new UserDbEntity {
      DisplayName = "Shopper",
      Uid = buyerId, Username = buyerId.ToString(), EncryptedPassword = "x",
      RoleId = UserRoleIds.Shopper,
    });
    _context.ShoppingLists.Add(new ShoppingListDbEntity {
      Icon = "cart",
      Color = "green",
      Id = listId, Name = "Weekly",
      Ownerships = [new ShoppingListOwnershipDbEntity { UserUid = buyerId }],
    });
    var snapshots = new List<PriceSnapshotDbEntity>();
    foreach (string name in new[] { "Milk", "Bread" }) {
      var snapshot = new PriceSnapshotDbEntity {
        Id = Guid.CreateVersion7(), PriceAmount = 1.25m,
        ObservedOn = DateOnly.FromDateTime(purchasedAt.AddDays(-1)),
        ProductFormat = new ProductFormatDbEntity {
          Id = Guid.CreateVersion7(), Quantity = 1, ImageUrl = string.Empty,
          UnitOfMeasure = "unit",
          Product = new ProductDbEntity {
            Id = Guid.CreateVersion7(), Name = name,
            Brand = new BrandDbEntity {
              Id = Guid.CreateVersion7(), Name = $"Brand {Guid.CreateVersion7()}",
            },
            SuperMarket = new MarketDbEntity {
              Id = Guid.CreateVersion7(), Name = $"Market {Guid.CreateVersion7()}",
            },
          },
        },
      };
      snapshots.Add(snapshot);
      _context.PriceSnapshots.Add(snapshot);
    }
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var original = Purchase.Create(new CreatePurchaseParams(
      Guid.CreateVersion7(), buyerId, listId, purchasedAt, [
        new CreatePurchaseItem(snapshots[0].Id, 2),
        new CreatePurchaseItem(snapshots[1].Id, 3),
      ]));
    await _repository.SaveAsync(original, TestContext.Current.CancellationToken);
    var replacement = Purchase.Create(new CreatePurchaseParams(
      original.Id.Value, buyerId, listId, purchasedAt,
      [new CreatePurchaseItem(snapshots[0].Id, 2)]));

    await _repository.SaveAsync(replacement, TestContext.Current.CancellationToken);

    Guid[] actual = await _context.PurchaseItems.AsNoTracking()
      .Select(item => item.PriceSnapshotId)
      .ToArrayAsync(TestContext.Current.CancellationToken);
    Assert.Equal(snapshots.Select(snapshot => snapshot.Id).Order(), actual.Order());
  }

  [Fact]
  public async Task SaveAsync_PreservesExistingItemAmounts() {
    var buyerId = Guid.CreateVersion7();
    var listId = Guid.CreateVersion7();
    var purchasedAt = new DateTime(2026, 8, 19, 12, 0, 0, DateTimeKind.Utc);
    _context.Users.Add(new UserDbEntity {
      DisplayName = "Shopper",
      Uid = buyerId, Username = buyerId.ToString(), EncryptedPassword = "x",
      RoleId = UserRoleIds.Shopper,
    });
    _context.ShoppingLists.Add(new ShoppingListDbEntity {
      Icon = "cart",
      Color = "green",
      Id = listId, Name = "Weekly",
      Ownerships = [new ShoppingListOwnershipDbEntity { UserUid = buyerId }],
    });
    var snapshots = new List<PriceSnapshotDbEntity>();
    foreach (string name in new[] { "Milk", "Bread" }) {
      var snapshot = new PriceSnapshotDbEntity {
        Id = Guid.CreateVersion7(), PriceAmount = 1.25m,
        ObservedOn = DateOnly.FromDateTime(purchasedAt.AddDays(-1)),
        ProductFormat = new ProductFormatDbEntity {
          Id = Guid.CreateVersion7(), Quantity = 1, ImageUrl = string.Empty,
          UnitOfMeasure = "unit",
          Product = new ProductDbEntity {
            Id = Guid.CreateVersion7(), Name = name,
            Brand = new BrandDbEntity {
              Id = Guid.CreateVersion7(), Name = $"Brand {Guid.CreateVersion7()}",
            },
            SuperMarket = new MarketDbEntity {
              Id = Guid.CreateVersion7(), Name = $"Market {Guid.CreateVersion7()}",
            },
          },
        },
      };
      snapshots.Add(snapshot);
      _context.PriceSnapshots.Add(snapshot);
    }
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    CreatePurchaseItem[] items = [
      new(snapshots[0].Id, 2),
      new(snapshots[1].Id, 3),
    ];
    var original = Purchase.Create(new CreatePurchaseParams(
      Guid.CreateVersion7(), buyerId, listId, purchasedAt, items));
    await _repository.SaveAsync(original, TestContext.Current.CancellationToken);
    var replacement = Purchase.Create(new CreatePurchaseParams(
      original.Id.Value, buyerId, listId, purchasedAt,
      [new CreatePurchaseItem(snapshots[0].Id, 9)]));

    await _repository.SaveAsync(replacement, TestContext.Current.CancellationToken);

    int[] actual = await _context.PurchaseItems.AsNoTracking()
      .Select(item => item.Amount).ToArrayAsync(TestContext.Current.CancellationToken);
    Assert.Equal(items.Select(item => item.Amount).Order(), actual.Order());
  }

  [Fact]
  public async Task SaveAsync_DoesNotAddItemsToExistingPurchase() {
    var buyerId = Guid.CreateVersion7();
    var listId = Guid.CreateVersion7();
    var purchasedAt = new DateTime(2026, 8, 19, 12, 0, 0, DateTimeKind.Utc);
    _context.Users.Add(new UserDbEntity {
      DisplayName = "Shopper",
      Uid = buyerId, Username = buyerId.ToString(), EncryptedPassword = "x",
      RoleId = UserRoleIds.Shopper,
    });
    _context.ShoppingLists.Add(new ShoppingListDbEntity {
      Icon = "cart",
      Color = "green",
      Id = listId, Name = "Weekly",
      Ownerships = [new ShoppingListOwnershipDbEntity { UserUid = buyerId }],
    });
    var snapshots = new List<PriceSnapshotDbEntity>();
    foreach (string name in new[] { "Milk", "Bread" }) {
      var snapshot = new PriceSnapshotDbEntity {
        Id = Guid.CreateVersion7(), PriceAmount = 1.25m,
        ObservedOn = DateOnly.FromDateTime(purchasedAt.AddDays(-1)),
        ProductFormat = new ProductFormatDbEntity {
          Id = Guid.CreateVersion7(), Quantity = 1, ImageUrl = string.Empty,
          UnitOfMeasure = "unit",
          Product = new ProductDbEntity {
            Id = Guid.CreateVersion7(), Name = name,
            Brand = new BrandDbEntity {
              Id = Guid.CreateVersion7(), Name = $"Brand {Guid.CreateVersion7()}",
            },
            SuperMarket = new MarketDbEntity {
              Id = Guid.CreateVersion7(), Name = $"Market {Guid.CreateVersion7()}",
            },
          },
        },
      };
      snapshots.Add(snapshot);
      _context.PriceSnapshots.Add(snapshot);
    }
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var original = Purchase.Create(new CreatePurchaseParams(
      Guid.CreateVersion7(), buyerId, listId, purchasedAt, [
        new CreatePurchaseItem(snapshots[0].Id, 2),
        new CreatePurchaseItem(snapshots[1].Id, 3),
      ]));
    await _repository.SaveAsync(original, TestContext.Current.CancellationToken);
    var addition = new PriceSnapshotDbEntity {
      Id = Guid.CreateVersion7(), ProductFormatId = snapshots[0].ProductFormatId,
      PriceAmount = 3m, ObservedOn = DateOnly.FromDateTime(purchasedAt),
    };
    _context.PriceSnapshots.Add(addition);
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var replacement = Purchase.Create(new CreatePurchaseParams(
      original.Id.Value, buyerId, listId, purchasedAt, [
        new CreatePurchaseItem(snapshots[0].Id, 2),
        new CreatePurchaseItem(snapshots[1].Id, 3),
        new CreatePurchaseItem(addition.Id, 4),
      ]));

    await _repository.SaveAsync(replacement, TestContext.Current.CancellationToken);

    Guid[] actual = await _context.PurchaseItems.AsNoTracking()
      .Select(item => item.PriceSnapshotId)
      .ToArrayAsync(TestContext.Current.CancellationToken);
    Assert.Equal(snapshots.Select(snapshot => snapshot.Id).Order(), actual.Order());
  }

  [Fact]
  public async Task SaveAsync_RepeatedSaveDoesNotDuplicateLines() {
    var buyerId = Guid.CreateVersion7();
    var listId = Guid.CreateVersion7();
    var purchasedAt = new DateTime(2026, 8, 19, 12, 0, 0, DateTimeKind.Utc);
    _context.Users.Add(new UserDbEntity {
      DisplayName = "Shopper",
      Uid = buyerId, Username = buyerId.ToString(), EncryptedPassword = "x",
      RoleId = UserRoleIds.Shopper,
    });
    _context.ShoppingLists.Add(new ShoppingListDbEntity {
      Icon = "cart",
      Color = "green",
      Id = listId, Name = "Weekly",
      Ownerships = [new ShoppingListOwnershipDbEntity { UserUid = buyerId }],
    });
    var snapshots = new List<PriceSnapshotDbEntity>();
    foreach (string name in new[] { "Milk", "Bread" }) {
      var snapshot = new PriceSnapshotDbEntity {
        Id = Guid.CreateVersion7(), PriceAmount = 1.25m,
        ObservedOn = DateOnly.FromDateTime(purchasedAt.AddDays(-1)),
        ProductFormat = new ProductFormatDbEntity {
          Id = Guid.CreateVersion7(), Quantity = 1, ImageUrl = string.Empty,
          UnitOfMeasure = "unit",
          Product = new ProductDbEntity {
            Id = Guid.CreateVersion7(), Name = name,
            Brand = new BrandDbEntity {
              Id = Guid.CreateVersion7(), Name = $"Brand {Guid.CreateVersion7()}",
            },
            SuperMarket = new MarketDbEntity {
              Id = Guid.CreateVersion7(), Name = $"Market {Guid.CreateVersion7()}",
            },
          },
        },
      };
      snapshots.Add(snapshot);
      _context.PriceSnapshots.Add(snapshot);
    }
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var purchase = Purchase.Create(new CreatePurchaseParams(
      Guid.CreateVersion7(), buyerId, listId, purchasedAt, [
        new CreatePurchaseItem(snapshots[0].Id, 2),
        new CreatePurchaseItem(snapshots[1].Id, 3),
      ]));
    await _repository.SaveAsync(purchase, TestContext.Current.CancellationToken);

    await _repository.SaveAsync(purchase, TestContext.Current.CancellationToken);

    Assert.Equal(2, await _context.PurchaseItems.CountAsync(
      TestContext.Current.CancellationToken));
  }

  [Fact]
  public async Task SaveAsync_PersistsNullBuyerReference() {
    var buyerId = Guid.CreateVersion7();
    var listId = Guid.CreateVersion7();
    var purchasedAt = new DateTime(2026, 8, 19, 12, 0, 0, DateTimeKind.Utc);
    _context.Users.Add(new UserDbEntity {
      DisplayName = "Shopper",
      Uid = buyerId, Username = buyerId.ToString(), EncryptedPassword = "x",
      RoleId = UserRoleIds.Shopper,
    });
    _context.ShoppingLists.Add(new ShoppingListDbEntity {
      Icon = "cart",
      Color = "green",
      Id = listId, Name = "Weekly",
      Ownerships = [new ShoppingListOwnershipDbEntity { UserUid = buyerId }],
    });
    var snapshots = new List<PriceSnapshotDbEntity>();
    foreach (string name in new[] { "Milk", "Bread" }) {
      var snapshot = new PriceSnapshotDbEntity {
        Id = Guid.CreateVersion7(), PriceAmount = 1.25m,
        ObservedOn = DateOnly.FromDateTime(purchasedAt.AddDays(-1)),
        ProductFormat = new ProductFormatDbEntity {
          Id = Guid.CreateVersion7(), Quantity = 1, ImageUrl = string.Empty,
          UnitOfMeasure = "unit",
          Product = new ProductDbEntity {
            Id = Guid.CreateVersion7(), Name = name,
            Brand = new BrandDbEntity {
              Id = Guid.CreateVersion7(), Name = $"Brand {Guid.CreateVersion7()}",
            },
            SuperMarket = new MarketDbEntity {
              Id = Guid.CreateVersion7(), Name = $"Market {Guid.CreateVersion7()}",
            },
          },
        },
      };
      snapshots.Add(snapshot);
      _context.PriceSnapshots.Add(snapshot);
    }
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var original = Purchase.Create(new CreatePurchaseParams(
      Guid.CreateVersion7(), buyerId, listId, purchasedAt, [
        new CreatePurchaseItem(snapshots[0].Id, 2),
        new CreatePurchaseItem(snapshots[1].Id, 3),
      ]));
    await _repository.SaveAsync(original, TestContext.Current.CancellationToken);
    await _context.Users
      .Where(row => row.Uid == buyerId)
      .ExecuteDeleteAsync(TestContext.Current.CancellationToken);
    Purchase? purchase = await _repository.GetAsync(original.Id.Value,
      TestContext.Current.CancellationToken);

    await _repository.SaveAsync(purchase!, TestContext.Current.CancellationToken);

    PurchaseDbEntity entity = await _context.Purchases.AsNoTracking()
      .SingleAsync(TestContext.Current.CancellationToken);
    Assert.Null(entity.UserUid);
  }

  [Fact]
  public async Task SaveAsync_PersistsNullListReference() {
    var buyerId = Guid.CreateVersion7();
    var listId = Guid.CreateVersion7();
    var purchasedAt = new DateTime(2026, 8, 19, 12, 0, 0, DateTimeKind.Utc);
    _context.Users.Add(new UserDbEntity {
      DisplayName = "Shopper",
      Uid = buyerId, Username = buyerId.ToString(), EncryptedPassword = "x",
      RoleId = UserRoleIds.Shopper,
    });
    _context.ShoppingLists.Add(new ShoppingListDbEntity {
      Icon = "cart",
      Color = "green",
      Id = listId, Name = "Weekly",
      Ownerships = [new ShoppingListOwnershipDbEntity { UserUid = buyerId }],
    });
    var snapshots = new List<PriceSnapshotDbEntity>();
    foreach (string name in new[] { "Milk", "Bread" }) {
      var snapshot = new PriceSnapshotDbEntity {
        Id = Guid.CreateVersion7(), PriceAmount = 1.25m,
        ObservedOn = DateOnly.FromDateTime(purchasedAt.AddDays(-1)),
        ProductFormat = new ProductFormatDbEntity {
          Id = Guid.CreateVersion7(), Quantity = 1, ImageUrl = string.Empty,
          UnitOfMeasure = "unit",
          Product = new ProductDbEntity {
            Id = Guid.CreateVersion7(), Name = name,
            Brand = new BrandDbEntity {
              Id = Guid.CreateVersion7(), Name = $"Brand {Guid.CreateVersion7()}",
            },
            SuperMarket = new MarketDbEntity {
              Id = Guid.CreateVersion7(), Name = $"Market {Guid.CreateVersion7()}",
            },
          },
        },
      };
      snapshots.Add(snapshot);
      _context.PriceSnapshots.Add(snapshot);
    }
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var original = Purchase.Create(new CreatePurchaseParams(
      Guid.CreateVersion7(), buyerId, listId, purchasedAt, [
        new CreatePurchaseItem(snapshots[0].Id, 2),
        new CreatePurchaseItem(snapshots[1].Id, 3),
      ]));
    await _repository.SaveAsync(original, TestContext.Current.CancellationToken);
    await _context.ShoppingLists
      .Where(row => row.Id == listId)
      .ExecuteDeleteAsync(TestContext.Current.CancellationToken);
    Purchase? purchase = await _repository.GetAsync(original.Id.Value,
      TestContext.Current.CancellationToken);

    await _repository.SaveAsync(purchase!, TestContext.Current.CancellationToken);

    PurchaseDbEntity entity = await _context.Purchases.AsNoTracking()
      .SingleAsync(TestContext.Current.CancellationToken);
    Assert.Null(entity.ShoppingListId);
  }

  [Fact]
  public async Task GetAsync_PreservesItemIdentities_WhenLoadedPurchaseIsSavedAgain() {
    // Arrange
    (Guid firstSnapshot, Guid secondSnapshot, Guid buyerId, Guid listId) = await SeedPurchaseReferencesAsync();
    var purchasedAt = new DateTime(2026, 8, 19, 12, 0, 0, DateTimeKind.Utc);
    var purchase = Purchase.Create(new CreatePurchaseParams(
      Guid.CreateVersion7(), buyerId, listId, purchasedAt,
      [new(firstSnapshot, 2), new(secondSnapshot, 3)]));
    await _repository.SaveAsync(purchase, TestContext.Current.CancellationToken);
    Guid[] persistedItemIds = await _context.PurchaseItems.AsNoTracking()
      .Select(item => item.Id).ToArrayAsync(TestContext.Current.CancellationToken);

    // Act
    Purchase? loaded = await _repository.GetAsync(purchase.Id.Value, TestContext.Current.CancellationToken);
    await _context.PurchaseItems.ExecuteDeleteAsync(TestContext.Current.CancellationToken);
    await _context.Purchases.ExecuteDeleteAsync(TestContext.Current.CancellationToken);
    await _repository.SaveAsync(loaded!, TestContext.Current.CancellationToken);

    // Assert
    Guid[] restoredItemIds = await _context.PurchaseItems.AsNoTracking()
      .Select(item => item.Id).ToArrayAsync(TestContext.Current.CancellationToken);
    Assert.Equal(persistedItemIds.Order(), restoredItemIds.Order());
  }
  [Fact]
  public async Task GetAsync_ReturnsNull_WhenPurchaseIsMissing() {
    Purchase? actual = await _repository.GetAsync(
      Guid.Parse("00000000-0000-7000-8000-000000000001"),
      TestContext.Current.CancellationToken);

    Assert.Null(actual);
  }

  [Fact]
  public async Task SaveAsync_PreservesHeader_WhenDuplicateContainsMissingSnapshot() {
    var buyerId = Guid.CreateVersion7();
    var listId = Guid.CreateVersion7();
    var purchasedAt = new DateTime(2026, 8, 19, 12, 0, 0, DateTimeKind.Utc);
    _context.Users.Add(new UserDbEntity {
      DisplayName = "Shopper",
      Uid = buyerId, Username = buyerId.ToString(), EncryptedPassword = "x",
      RoleId = UserRoleIds.Shopper,
    });
    _context.ShoppingLists.Add(new ShoppingListDbEntity {
      Icon = "cart",
      Color = "green",
      Id = listId, Name = "Weekly",
      Ownerships = [new ShoppingListOwnershipDbEntity { UserUid = buyerId }],
    });
    var snapshots = new List<PriceSnapshotDbEntity>();
    foreach (string name in new[] { "Milk", "Bread" }) {
      var snapshot = new PriceSnapshotDbEntity {
        Id = Guid.CreateVersion7(), PriceAmount = 1.25m,
        ObservedOn = DateOnly.FromDateTime(purchasedAt.AddDays(-1)),
        ProductFormat = new ProductFormatDbEntity {
          Id = Guid.CreateVersion7(), Quantity = 1, ImageUrl = string.Empty,
          UnitOfMeasure = "unit",
          Product = new ProductDbEntity {
            Id = Guid.CreateVersion7(), Name = name,
            Brand = new BrandDbEntity {
              Id = Guid.CreateVersion7(), Name = $"Brand {Guid.CreateVersion7()}",
            },
            SuperMarket = new MarketDbEntity {
              Id = Guid.CreateVersion7(), Name = $"Market {Guid.CreateVersion7()}",
            },
          },
        },
      };
      snapshots.Add(snapshot);
      _context.PriceSnapshots.Add(snapshot);
    }
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var original = Purchase.Create(new CreatePurchaseParams(
      Guid.CreateVersion7(), buyerId, listId, purchasedAt, [
        new CreatePurchaseItem(snapshots[0].Id, 2),
        new CreatePurchaseItem(snapshots[1].Id, 3),
      ]));
    await _repository.SaveAsync(original, TestContext.Current.CancellationToken);
    var replacement = Purchase.Create(new CreatePurchaseParams(
      original.Id.Value, buyerId, listId, purchasedAt.AddHours(1),
      [new CreatePurchaseItem(
        Guid.Parse("00000000-0000-7000-8000-000000000001"), 9)]));

    await _repository.SaveAsync(replacement, TestContext.Current.CancellationToken);

    DateTime actual = await _context.Purchases.AsNoTracking()
      .Select(purchase => purchase.PurchasedAt)
      .SingleAsync(TestContext.Current.CancellationToken);
    Assert.Equal(purchasedAt, actual);
  }

  [Fact]
  public async Task SaveAsync_PreservesItemIds_WhenDuplicateContainsMissingSnapshot() {
    var buyerId = Guid.CreateVersion7();
    var listId = Guid.CreateVersion7();
    var purchasedAt = new DateTime(2026, 8, 19, 12, 0, 0, DateTimeKind.Utc);
    _context.Users.Add(new UserDbEntity {
      DisplayName = "Shopper",
      Uid = buyerId, Username = buyerId.ToString(), EncryptedPassword = "x",
      RoleId = UserRoleIds.Shopper,
    });
    _context.ShoppingLists.Add(new ShoppingListDbEntity {
      Icon = "cart",
      Color = "green",
      Id = listId, Name = "Weekly",
      Ownerships = [new ShoppingListOwnershipDbEntity { UserUid = buyerId }],
    });
    var snapshots = new List<PriceSnapshotDbEntity>();
    foreach (string name in new[] { "Milk", "Bread" }) {
      var snapshot = new PriceSnapshotDbEntity {
        Id = Guid.CreateVersion7(), PriceAmount = 1.25m,
        ObservedOn = DateOnly.FromDateTime(purchasedAt.AddDays(-1)),
        ProductFormat = new ProductFormatDbEntity {
          Id = Guid.CreateVersion7(), Quantity = 1, ImageUrl = string.Empty,
          UnitOfMeasure = "unit",
          Product = new ProductDbEntity {
            Id = Guid.CreateVersion7(), Name = name,
            Brand = new BrandDbEntity {
              Id = Guid.CreateVersion7(), Name = $"Brand {Guid.CreateVersion7()}",
            },
            SuperMarket = new MarketDbEntity {
              Id = Guid.CreateVersion7(), Name = $"Market {Guid.CreateVersion7()}",
            },
          },
        },
      };
      snapshots.Add(snapshot);
      _context.PriceSnapshots.Add(snapshot);
    }
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var original = Purchase.Create(new CreatePurchaseParams(
      Guid.CreateVersion7(), buyerId, listId, purchasedAt, [
        new CreatePurchaseItem(snapshots[0].Id, 2),
        new CreatePurchaseItem(snapshots[1].Id, 3),
      ]));
    await _repository.SaveAsync(original, TestContext.Current.CancellationToken);
    Guid[] persistedItemIds = await _context.PurchaseItems.AsNoTracking()
      .Select(item => item.Id).ToArrayAsync(TestContext.Current.CancellationToken);
    var replacement = Purchase.Create(new CreatePurchaseParams(
      original.Id.Value, buyerId, listId, purchasedAt.AddHours(1),
      [new CreatePurchaseItem(
        Guid.Parse("00000000-0000-7000-8000-000000000001"), 9)]));

    await _repository.SaveAsync(replacement, TestContext.Current.CancellationToken);

    Guid[] actual = await _context.PurchaseItems.AsNoTracking()
      .Select(item => item.Id).ToArrayAsync(TestContext.Current.CancellationToken);
    Assert.Equal(persistedItemIds.Order(), actual.Order());
  }

  [Fact]
  public async Task SaveAsync_DoesNotPersistRoot_WhenChildInsertFails() {
    var buyerId = Guid.CreateVersion7();
    var listId = Guid.CreateVersion7();
    var purchasedAt = new DateTime(2026, 8, 19, 12, 0, 0, DateTimeKind.Utc);
    _context.Users.Add(new UserDbEntity {
      DisplayName = "Shopper",
      Uid = buyerId, Username = buyerId.ToString(), EncryptedPassword = "x",
      RoleId = UserRoleIds.Shopper,
    });
    _context.ShoppingLists.Add(new ShoppingListDbEntity {
      Icon = "cart",
      Color = "green",
      Id = listId, Name = "Weekly",
      Ownerships = [new ShoppingListOwnershipDbEntity { UserUid = buyerId }],
    });
    var snapshots = new List<PriceSnapshotDbEntity>();
    foreach (string name in new[] { "Milk", "Bread" }) {
      var snapshot = new PriceSnapshotDbEntity {
        Id = Guid.CreateVersion7(), PriceAmount = 1.25m,
        ObservedOn = DateOnly.FromDateTime(purchasedAt.AddDays(-1)),
        ProductFormat = new ProductFormatDbEntity {
          Id = Guid.CreateVersion7(), Quantity = 1, ImageUrl = string.Empty,
          UnitOfMeasure = "unit",
          Product = new ProductDbEntity {
            Id = Guid.CreateVersion7(), Name = name,
            Brand = new BrandDbEntity {
              Id = Guid.CreateVersion7(), Name = $"Brand {Guid.CreateVersion7()}",
            },
            SuperMarket = new MarketDbEntity {
              Id = Guid.CreateVersion7(), Name = $"Market {Guid.CreateVersion7()}",
            },
          },
        },
      };
      snapshots.Add(snapshot);
      _context.PriceSnapshots.Add(snapshot);
    }
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var original = Purchase.Create(new CreatePurchaseParams(
      Guid.CreateVersion7(), buyerId, listId, purchasedAt, [
        new CreatePurchaseItem(snapshots[0].Id, 2),
        new CreatePurchaseItem(snapshots[1].Id, 3),
      ]));
    var invalid = Purchase.Create(new CreatePurchaseParams(
      original.Id.Value, buyerId, listId, purchasedAt,
      [new CreatePurchaseItem(
        Guid.Parse("00000000-0000-7000-8000-000000000001"), 1)]));

    _ = await Record.ExceptionAsync(() => _repository.SaveAsync(
      invalid, TestContext.Current.CancellationToken));

    Assert.Empty(await _context.Purchases.AsNoTracking()
      .ToArrayAsync(TestContext.Current.CancellationToken));
  }

  [Fact]
  public async Task SaveAsync_PropagatesCancellation() {
    var buyerId = Guid.CreateVersion7();
    var listId = Guid.CreateVersion7();
    var purchasedAt = new DateTime(2026, 8, 19, 12, 0, 0, DateTimeKind.Utc);
    _context.Users.Add(new UserDbEntity {
      DisplayName = "Shopper",
      Uid = buyerId, Username = buyerId.ToString(), EncryptedPassword = "x",
      RoleId = UserRoleIds.Shopper,
    });
    _context.ShoppingLists.Add(new ShoppingListDbEntity {
      Icon = "cart",
      Color = "green",
      Id = listId, Name = "Weekly",
      Ownerships = [new ShoppingListOwnershipDbEntity { UserUid = buyerId }],
    });
    var snapshots = new List<PriceSnapshotDbEntity>();
    foreach (string name in new[] { "Milk", "Bread" }) {
      var snapshot = new PriceSnapshotDbEntity {
        Id = Guid.CreateVersion7(), PriceAmount = 1.25m,
        ObservedOn = DateOnly.FromDateTime(purchasedAt.AddDays(-1)),
        ProductFormat = new ProductFormatDbEntity {
          Id = Guid.CreateVersion7(), Quantity = 1, ImageUrl = string.Empty,
          UnitOfMeasure = "unit",
          Product = new ProductDbEntity {
            Id = Guid.CreateVersion7(), Name = name,
            Brand = new BrandDbEntity {
              Id = Guid.CreateVersion7(), Name = $"Brand {Guid.CreateVersion7()}",
            },
            SuperMarket = new MarketDbEntity {
              Id = Guid.CreateVersion7(), Name = $"Market {Guid.CreateVersion7()}",
            },
          },
        },
      };
      snapshots.Add(snapshot);
      _context.PriceSnapshots.Add(snapshot);
    }
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var purchase = Purchase.Create(new CreatePurchaseParams(
      Guid.CreateVersion7(), buyerId, listId, purchasedAt, [
        new CreatePurchaseItem(snapshots[0].Id, 2),
        new CreatePurchaseItem(snapshots[1].Id, 3),
      ]));
    using var source = new CancellationTokenSource();
    await source.CancelAsync();

    await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
      _repository.SaveAsync(purchase, source.Token));
  }

  [Fact]
  public async Task SaveAsync_RejectsNullAggregate() {
    await Assert.ThrowsAsync<ArgumentNullException>(() =>
      _repository.SaveAsync(null!, TestContext.Current.CancellationToken));
  }

  [Fact]
  public async Task Persistence_RetainsReceipt_WhenBuyerIsDeleted() {
    var buyerId = Guid.CreateVersion7();
    var listId = Guid.CreateVersion7();
    var purchasedAt = new DateTime(2026, 8, 19, 12, 0, 0, DateTimeKind.Utc);
    _context.Users.Add(new UserDbEntity {
      DisplayName = "Shopper",
      Uid = buyerId, Username = buyerId.ToString(), EncryptedPassword = "x",
      RoleId = UserRoleIds.Shopper,
    });
    _context.ShoppingLists.Add(new ShoppingListDbEntity {
      Icon = "cart",
      Color = "green",
      Id = listId, Name = "Weekly",
      Ownerships = [new ShoppingListOwnershipDbEntity { UserUid = buyerId }],
    });
    var snapshots = new List<PriceSnapshotDbEntity>();
    foreach (string name in new[] { "Milk", "Bread" }) {
      var snapshot = new PriceSnapshotDbEntity {
        Id = Guid.CreateVersion7(), PriceAmount = 1.25m,
        ObservedOn = DateOnly.FromDateTime(purchasedAt.AddDays(-1)),
        ProductFormat = new ProductFormatDbEntity {
          Id = Guid.CreateVersion7(), Quantity = 1, ImageUrl = string.Empty,
          UnitOfMeasure = "unit",
          Product = new ProductDbEntity {
            Id = Guid.CreateVersion7(), Name = name,
            Brand = new BrandDbEntity {
              Id = Guid.CreateVersion7(), Name = $"Brand {Guid.CreateVersion7()}",
            },
            SuperMarket = new MarketDbEntity {
              Id = Guid.CreateVersion7(), Name = $"Market {Guid.CreateVersion7()}",
            },
          },
        },
      };
      snapshots.Add(snapshot);
      _context.PriceSnapshots.Add(snapshot);
    }
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var purchase = Purchase.Create(new CreatePurchaseParams(
      Guid.CreateVersion7(), buyerId, listId, purchasedAt, [
        new CreatePurchaseItem(snapshots[0].Id, 2),
        new CreatePurchaseItem(snapshots[1].Id, 3),
      ]));
    await _repository.SaveAsync(purchase, TestContext.Current.CancellationToken);

    await _context.Users
      .Where(row => row.Uid == buyerId)
      .ExecuteDeleteAsync(TestContext.Current.CancellationToken);

    Assert.Equal(2, await _context.PurchaseItems.AsNoTracking()
      .CountAsync(TestContext.Current.CancellationToken));
  }

  [Fact]
  public async Task Persistence_RetainsReceipt_WhenListIsDeleted() {
    var buyerId = Guid.CreateVersion7();
    var listId = Guid.CreateVersion7();
    var purchasedAt = new DateTime(2026, 8, 19, 12, 0, 0, DateTimeKind.Utc);
    _context.Users.Add(new UserDbEntity {
      DisplayName = "Shopper",
      Uid = buyerId, Username = buyerId.ToString(), EncryptedPassword = "x",
      RoleId = UserRoleIds.Shopper,
    });
    _context.ShoppingLists.Add(new ShoppingListDbEntity {
      Icon = "cart",
      Color = "green",
      Id = listId, Name = "Weekly",
      Ownerships = [new ShoppingListOwnershipDbEntity { UserUid = buyerId }],
    });
    var snapshots = new List<PriceSnapshotDbEntity>();
    foreach (string name in new[] { "Milk", "Bread" }) {
      var snapshot = new PriceSnapshotDbEntity {
        Id = Guid.CreateVersion7(), PriceAmount = 1.25m,
        ObservedOn = DateOnly.FromDateTime(purchasedAt.AddDays(-1)),
        ProductFormat = new ProductFormatDbEntity {
          Id = Guid.CreateVersion7(), Quantity = 1, ImageUrl = string.Empty,
          UnitOfMeasure = "unit",
          Product = new ProductDbEntity {
            Id = Guid.CreateVersion7(), Name = name,
            Brand = new BrandDbEntity {
              Id = Guid.CreateVersion7(), Name = $"Brand {Guid.CreateVersion7()}",
            },
            SuperMarket = new MarketDbEntity {
              Id = Guid.CreateVersion7(), Name = $"Market {Guid.CreateVersion7()}",
            },
          },
        },
      };
      snapshots.Add(snapshot);
      _context.PriceSnapshots.Add(snapshot);
    }
    await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
    var purchase = Purchase.Create(new CreatePurchaseParams(
      Guid.CreateVersion7(), buyerId, listId, purchasedAt, [
        new CreatePurchaseItem(snapshots[0].Id, 2),
        new CreatePurchaseItem(snapshots[1].Id, 3),
      ]));
    await _repository.SaveAsync(purchase, TestContext.Current.CancellationToken);

    await _context.ShoppingLists
      .Where(row => row.Id == listId)
      .ExecuteDeleteAsync(TestContext.Current.CancellationToken);

    Assert.Equal(2, await _context.PurchaseItems.AsNoTracking()
      .CountAsync(TestContext.Current.CancellationToken));
  }
}