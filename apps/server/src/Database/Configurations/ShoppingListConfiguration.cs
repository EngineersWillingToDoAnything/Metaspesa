using Metaspesa.Database.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Metaspesa.Database.Configurations;

internal class ShoppingListConfiguration : IEntityTypeConfiguration<ShoppingListDbEntity> {
  public void Configure(EntityTypeBuilder<ShoppingListDbEntity> builder) {
    builder.ToTable("shopping_lists", "shopping",
      t => t.HasComment("Shopping lists created by users, can be shared among multiple users"));

    builder.HasKey(e => e.Id).HasName("pk_shopping_list");

    builder.Property(e => e.Id)
      .HasColumnName("id")
      .ValueGeneratedNever();

    builder.Property(e => e.Name)
      .HasColumnName("name")
      .IsRequired();

    builder.Property(e => e.Icon)
      .HasColumnName("icon")
      .IsRequired();

    builder.Property(e => e.Color)
      .HasColumnName("color")
      .IsRequired();

    builder.Property(e => e.DeletedAt)
      .HasColumnName("deleted_at")
      .IsRequired(false);

    builder.HasMany(e => e.Items)
      .WithOne(e => e.ShoppingList)
      .HasForeignKey(e => e.ShoppingListId)
      .OnDelete(DeleteBehavior.Cascade);

    builder.HasMany(e => e.Ownerships)
      .WithOne(e => e.ShoppingList)
      .HasForeignKey(e => e.ShoppingListId)
      .OnDelete(DeleteBehavior.Cascade);
  }
}