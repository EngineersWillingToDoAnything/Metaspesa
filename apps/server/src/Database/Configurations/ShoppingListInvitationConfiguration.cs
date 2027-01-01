using Metaspesa.Database.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Metaspesa.Database.Configurations;

internal sealed class ShoppingListInvitationConfiguration : IEntityTypeConfiguration<ShoppingListInvitationDbEntity> {
  public void Configure(
    EntityTypeBuilder<ShoppingListInvitationDbEntity> builder
  ) {
    builder.ToTable("shopping_list_invitations", "shopping", table =>
      table.HasComment("Username invitations to co-own shopping lists and their recipient inbox state"));

    builder.HasKey(invite => invite.Id);

    builder.Property(invite => invite.Id)
      .HasColumnName("id")
      .ValueGeneratedNever();

    builder.Property(invite => invite.ListId)
      .HasColumnName("list_id");

    builder.Property(invite => invite.SenderId)
      .HasColumnName("sender_id");

    builder.Property(invite => invite.RecipientId)
      .HasColumnName("recipient_id");

    builder.Property(invite => invite.ExpiresAt)
      .HasColumnName("expires_at");

    builder.Property(invite => invite.Status)
      .HasColumnName("status")
      .HasConversion<string>()
      .HasMaxLength(16);

    builder.Property(invite => invite.Seen)
      .HasColumnName("seen");

    builder.HasIndex(invite => new { invite.RecipientId, invite.ListId });

    builder.HasOne(invite => invite.List)
      .WithMany()
      .HasForeignKey(invite => invite.ListId);

    builder.HasOne(invite => invite.Sender)
      .WithMany()
      .HasForeignKey(invite => invite.SenderId);

    builder.HasOne(invite => invite.Recipient)
      .WithMany()
      .HasForeignKey(invite => invite.RecipientId);
  }
}