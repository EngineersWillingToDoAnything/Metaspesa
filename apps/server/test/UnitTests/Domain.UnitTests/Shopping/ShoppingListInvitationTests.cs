using Metaspesa.Domain.Shopping;
using Metaspesa.Domain.Shopping.Errors;
using Metaspesa.Domain.Shopping.Events;

namespace Metaspesa.Domain.UnitTests.Shopping;

public class ShoppingListInvitationTests {
  private static readonly DateTimeOffset SentAt = new(2026, 12, 31, 10, 0, 0, TimeSpan.Zero);

  [Fact]
  public void Create_SetsPendingStatus() {
    // Act
    var invitation = ShoppingListInvitation.Create(
      Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), SentAt);

    // Assert
    Assert.True(invitation.IsPending(SentAt));
  }

  [Fact]
  public void Accept_SetsAcceptedStatus() {
    // Arrange
    var recipientId = Guid.CreateVersion7();
    var invitation = ShoppingListInvitation.Create(
      Guid.CreateVersion7(), Guid.CreateVersion7(), recipientId, SentAt);

    // Act
    invitation.Accept(recipientId, SentAt);

    // Assert
    Assert.True(invitation.WasAccepted());
  }

  [Fact]
  public void Accept_RecordsOwnershipGrant() {
    // Arrange
    var listId = Guid.CreateVersion7();
    var recipientId = Guid.CreateVersion7();
    var invitation = ShoppingListInvitation.Create(
      listId, Guid.CreateVersion7(), recipientId, SentAt);
    DateTimeOffset acceptedAt = SentAt.AddHours(1);

    // Act
    invitation.Accept(recipientId, acceptedAt);

    // Assert
    var expected = new ShoppingListInvitationAccepted(
      listId, recipientId, acceptedAt);
    Assert.Equal(expected, invitation.FlushDomainEvents().Single());
  }

  [Fact]
  public void Accept_RejectsAnAlreadyAcceptedInvitation() {
    // Arrange
    var recipientId = Guid.CreateVersion7();
    var invitation = ShoppingListInvitation.Create(
      Guid.CreateVersion7(), Guid.CreateVersion7(), recipientId, SentAt);
    invitation.Accept(recipientId, SentAt);

    // Act
    void action() => invitation.Accept(recipientId, SentAt);

    // Assert
    Assert.Throws<ShoppingListInvitationAlreadyResolvedException>(action);
  }

  [Fact]
  public void Accept_RejectsInvitationAtExpiry() {
    // Arrange
    var recipientId = Guid.CreateVersion7();
    var invitation = ShoppingListInvitation.Create(
      Guid.CreateVersion7(), Guid.CreateVersion7(), recipientId, SentAt);
    DateTimeOffset expiresAt = SentAt.AddDays(1);

    // Act
    void action() => invitation.Accept(recipientId, expiresAt);

    // Assert
    Assert.Throws<ShoppingListInvitationExpiredException>(action);
  }

  [Fact]
  public void Decline_SetsDeclinedStatus() {
    // Arrange
    var recipientId = Guid.CreateVersion7();
    var invitation = ShoppingListInvitation.Create(
      Guid.CreateVersion7(), Guid.CreateVersion7(), recipientId, SentAt);

    // Act
    invitation.Decline(recipientId, SentAt);

    // Assert
    Assert.True(invitation.WasDeclined());
  }

  [Fact]
  public void Decline_RejectsAnotherShopper() {
    // Arrange
    var senderId = Guid.CreateVersion7();
    var invitation = ShoppingListInvitation.Create(
      Guid.CreateVersion7(), senderId, Guid.CreateVersion7(), SentAt);

    // Act
    void action() => invitation.Decline(senderId, SentAt);

    // Assert
    Assert.Throws<InvalidShoppingListInvitationRecipientException>(action);
  }

  [Fact]
  public void ResolveAfterAcceptance_SetsResolvedStatus() {
    // Arrange
    var listId = Guid.CreateVersion7();
    var recipientId = Guid.CreateVersion7();
    var invitation = ShoppingListInvitation.Create(
      listId, Guid.CreateVersion7(), recipientId, SentAt);

    // Act
    invitation.ResolveAfterAcceptance(listId, recipientId, SentAt);

    // Assert
    Assert.True(invitation.WasResolved());
  }

  [Fact]
  public void ResolveAfterAcceptance_RejectsAnotherList() {
    // Arrange
    var recipientId = Guid.CreateVersion7();
    var invitation = ShoppingListInvitation.Create(
      Guid.CreateVersion7(), Guid.CreateVersion7(), recipientId, SentAt);

    // Act
    void action() => invitation.ResolveAfterAcceptance(
      Guid.CreateVersion7(), recipientId, SentAt);

    // Assert
    Assert.Throws<ShoppingListInvitationListMismatchException>(action);
  }

  [Fact]
  public void MarkSeen_SetsSeenState() {
    // Arrange
    var recipientId = Guid.CreateVersion7();
    var invitation = ShoppingListInvitation.Create(
      Guid.CreateVersion7(), Guid.CreateVersion7(), recipientId, SentAt);

    // Act
    invitation.MarkSeen(recipientId);

    // Assert
    Assert.True(invitation.WasSeen());
  }

  [Fact]
  public void MarkSeen_LeavesInvitationPending() {
    // Arrange
    var recipientId = Guid.CreateVersion7();
    var invitation = ShoppingListInvitation.Create(
      Guid.CreateVersion7(), Guid.CreateVersion7(), recipientId, SentAt);

    // Act
    invitation.MarkSeen(recipientId);

    // Assert
    Assert.True(invitation.IsPending(SentAt));
  }

  [Fact]
  public void MarkSeen_RejectsDifferentRecipient() {
    // Arrange
    var recipientId = Guid.CreateVersion7();
    var invitation = ShoppingListInvitation.Create(
      Guid.CreateVersion7(), Guid.CreateVersion7(), recipientId, SentAt);

    // Act
    void action() => invitation.MarkSeen(Guid.CreateVersion7());

    // Assert
    Assert.Throws<InvalidShoppingListInvitationRecipientException>(action);
  }
}
