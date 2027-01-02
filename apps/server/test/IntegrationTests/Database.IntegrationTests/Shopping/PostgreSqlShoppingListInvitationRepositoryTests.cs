using Metaspesa.Database.Entities;
using Metaspesa.Database.Repositories;
using Metaspesa.Domain.Identity;
using Metaspesa.Domain.Shopping;
using Microsoft.EntityFrameworkCore;

namespace Metaspesa.Database.IntegrationTests.Shopping;

[Collection("Database")]
public class PostgreSqlShoppingListInvitationRepositoryTests : IAsyncLifetime {
  private static readonly DateTimeOffset Now = new(2026, 12, 31, 10, 0, 0, TimeSpan.Zero);

  private readonly MainContext _context;
  private readonly PostgreSqlShoppingListInvitationRepository _invitations;

  public PostgreSqlShoppingListInvitationRepositoryTests(DatabaseFixture fixture) {
    _context = fixture.CreateContext();
    _invitations = new PostgreSqlShoppingListInvitationRepository(_context);
  }

  public async ValueTask InitializeAsync() {
    CancellationToken token = TestContext.Current.CancellationToken;
    if (!await _context.UserRoles.AnyAsync(role => role.Id == UserRoleIds.Shopper, token)) {
      _context.UserRoles.Add(new UserRoleDbEntity {
        Id = UserRoleIds.Shopper,
        Name = nameof(Role.Shopper),
        Description = "Regular user who manages shopping lists",
      });
      await _context.SaveChangesAsync(token);
    }
  }

  public async ValueTask DisposeAsync() {
    await _context.DisposeAsync();
    GC.SuppressFinalize(this);
  }

  [Fact]
  public async Task GetUnseenPendingAsync_ReturnsAllRequestedInvitations() {
    // Arrange
    CancellationToken token = TestContext.Current.CancellationToken;
    Guid senderId = await SeedShopperAsync(token);
    Guid recipientId = await SeedShopperAsync(token);
    Guid otherRecipientId = await SeedShopperAsync(token);
    Guid listId = await SeedListAsync(senderId, token);
    var eligible = ShoppingListInvitation.Create(listId, senderId, recipientId, Now);
    var unRequested = ShoppingListInvitation.Create(listId, senderId, recipientId, Now);
    var expired = ShoppingListInvitation.Create(listId, senderId, recipientId, Now.AddDays(-1));
    var otherRecipient = ShoppingListInvitation.Create(listId, senderId, otherRecipientId, Now);
    var declined = ShoppingListInvitation.Create(listId, senderId, recipientId, Now);
    declined.Decline(recipientId, Now);
    var seen = ShoppingListInvitation.Create(listId, senderId, recipientId, Now);
    seen.MarkSeen(recipientId);
    foreach (ShoppingListInvitation invitation in new[] { eligible, unRequested, expired, otherRecipient, declined, seen }) {
      await _invitations.SaveAsync(invitation, token);
    }
    Guid[] invitationIds = [
      eligible.Id.Value,
      expired.Id.Value,
      otherRecipient.Id.Value,
      declined.Id.Value,
      seen.Id.Value
    ];

    // Act
    IReadOnlyList<ShoppingListInvitation> eligibleInvitations = await _invitations.GetAsync(
      invitationIds, token);

    // Assert
    Assert.Equal(invitationIds, eligibleInvitations.Select(invitation => invitation.Id.Value));
  }

  [Fact]
  public async Task GetPendingForListAsync_ReturnsOnlyActiveInvitationsForTheRecipientAndList() {
    // Arrange
    CancellationToken token = TestContext.Current.CancellationToken;
    Guid senderId = await SeedShopperAsync(token);
    Guid recipientId = await SeedShopperAsync(token);
    Guid otherRecipientId = await SeedShopperAsync(token);
    Guid listId = await SeedListAsync(senderId, token);
    Guid otherListId = await SeedListAsync(senderId, token);
    var eligible = ShoppingListInvitation.Create(listId, senderId, recipientId, Now);
    eligible.MarkSeen(recipientId);
    var expired = ShoppingListInvitation.Create(listId, senderId, recipientId, Now.AddDays(-1));
    var otherRecipient = ShoppingListInvitation.Create(listId, senderId, otherRecipientId, Now);
    var otherList = ShoppingListInvitation.Create(otherListId, senderId, recipientId, Now);
    var accepted = ShoppingListInvitation.Create(listId, senderId, recipientId, Now);
    accepted.Accept(recipientId, Now);
    foreach (ShoppingListInvitation invitation in new[] { eligible, expired, otherRecipient, otherList, accepted }) {
      await _invitations.SaveAsync(invitation, token);
    }

    // Act
    IReadOnlyList<ShoppingListInvitation> pending = await _invitations.GetPendingForListAsync(
      recipientId, listId, Now, token);

    // Assert
    Assert.Equal([eligible.Id], pending.Select(invitation => invitation.Id));
  }

  private async Task<Guid> SeedShopperAsync(CancellationToken cancellationToken) {
    var id = Guid.CreateVersion7();
    _context.Users.Add(new UserDbEntity {
      DisplayName = "Shopper",
      Uid = id,
      Username = id.ToString(),
      EncryptedPassword = "x",
      RoleId = UserRoleIds.Shopper,
    });
    await _context.SaveChangesAsync(cancellationToken);
    return id;
  }

  private async Task<Guid> SeedListAsync(Guid senderId, CancellationToken cancellationToken) {
    var list = ShoppingList.Create(new CreateShoppingListParams(senderId, "Weekly groceries", "cart", "green"));
    var repository = new PostgreSqlShoppingListRepository(_context);
    await repository.SaveAsync(list, cancellationToken);
    return list.Id.Value;
  }
}