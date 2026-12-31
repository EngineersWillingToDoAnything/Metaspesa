using Metaspesa.Domain.Identity;
using Metaspesa.Domain.Identity.Errors;

namespace Metaspesa.Domain.UnitTests.Identity;

public static class UserTest {
  [Theory]
  [InlineData(0)]
  [InlineData(99)]
  public static void Rehydrate_AcceptsPersistedValuesThatCreationRejects(
    int storedRole
  ) {
    // Arrange
    var persisted = new UserPrimitives(Guid.Empty, "legacy user", "", storedRole, "legacy user");

    // Act
    var user = User.Rehydrate(persisted);

    // Assert
    Assert.Equal((Role)storedRole, user.Role);
  }

  [Fact]
  public static void Rehydrate_PreservesState() {
    // Arrange
    var original = User.Create("shopper", "password_hash", "Shopper");

    // Act
    var restored = User.Rehydrate(original.ToPrimitives());

    // Assert
    Assert.Equivalent(original, restored);
  }

  [Fact]
  public static void Rehydrate_DoesNotRaiseDomainEvents() {
    // Arrange
    var persisted = new UserPrimitives(
      Guid.Parse("00000000-0000-7000-8000-000000000001"),
      "estela",
      "hashed",
      (int)Role.Shopper, "Estela");

    // Act
    var user = User.Rehydrate(persisted);

    // Assert
    Assert.Empty(user.FlushDomainEvents());
  }

  [Fact(DisplayName = "Creates shopper user")]
  public static void User_CreatedAsShopper_WhenValuesAreValid() {
    // Act
    var user = User.Create("estela", "hashed", "Shopper");

    // Assert
    Assert.Equal(Role.Shopper, user.Role);
  }

  [Fact(DisplayName = "Creates user with supplied username")]
  public static void User_CreatedWithSuppliedUsername_WhenValuesAreValid() {
    // Act
    var user = User.Create("estela", "hashed", "Shopper");

    // Assert
    Assert.Equal("estela", user.Username.Value);
  }

  [Fact(DisplayName = "Creates user with supplied password hash")]
  public static void User_CreatedWithSuppliedPasswordHash_WhenValuesAreValid() {
    // Act
    var user = User.Create("estela", "hashed", "Shopper");

    // Assert
    Assert.Equal("hashed", user.PasswordHash.Value);
  }

  [Fact(DisplayName = "Creates user with version 7 identifier")]
  public static void User_CreatedWithVersion7Identifier_WhenValuesAreValid() {
    // Act
    var user = User.Create("estela", "hashed", "Shopper");

    // Assert
    Assert.Equal(7, user.Id.Value.Version);
  }

  [Theory(DisplayName = "Rejects invalid username")]
  [InlineData(null)]
  [InlineData("")]
  [InlineData(" ")]
  public static void User_ThrowsInvalidUsernameException_WhenUsernameIsInvalid(
    string? username
  ) {
    // Act & Assert
    Assert.Throws<InvalidUsernameException>(() => User.Create(username!, "hashed", "Shopper"));
  }

  [Theory(DisplayName = "Rejects invalid password hash")]
  [InlineData(null)]
  [InlineData("")]
  [InlineData(" ")]
  public static void User_ThrowsInvalidPasswordHashException_WhenPasswordHashIsInvalid(
    string? passwordHash
  ) {
    // Act & Assert
    Assert.Throws<InvalidPasswordHashException>(
      () => User.Create("estela", passwordHash!, "Shopper"));
  }

  [Fact]
  public static void ChangeDisplayName_SetsTrimmedName() {
    var user = User.Create("estela", "hashed", "Estela");

    user.ChangeDisplayName("  Estela Garza  ");

    Assert.True(user.HasDisplayName("Estela Garza"));
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData(" \t\r\n ")]
  public static void ChangeDisplayName_RejectsBlankNameAndPreservesCurrentName(string? name) {
    var user = User.Create("estela", "hashed", "Estela");

    Assert.Throws<InvalidDisplayNameException>(() => user.ChangeDisplayName(name!));
    Assert.True(user.HasDisplayName("Estela"));
  }

  [Fact]
  public static void ToPrimitives_PreservesUserState() {
    // Arrange
    var user = User.Create("shopper", "password_hash", "Shopper");
    var expected = new UserPrimitives(
      user.Id.Value, "shopper", "password_hash", (int)Role.Shopper, "Shopper");

    // Act
    UserPrimitives state = user.ToPrimitives();

    // Assert
    Assert.Equal(expected, state);
  }
}