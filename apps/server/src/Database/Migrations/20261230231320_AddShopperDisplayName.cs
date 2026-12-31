using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Metaspesa.Database.Migrations;

/// <inheritdoc />
public partial class AddShopperDisplayName : Migration {
  /// <inheritdoc />
  protected override void Up(MigrationBuilder migrationBuilder) {
    // Apply during maintenance with the previous registration API stopped.
    migrationBuilder.AddColumn<string>(
        name: "display_name",
        schema: "identity",
        table: "users",
        type: "character varying(255)",
        maxLength: 255,
        nullable: true);

    migrationBuilder.Sql("""
      UPDATE identity.users SET display_name = username;
      ALTER TABLE identity.users ALTER COLUMN display_name SET NOT NULL;
      """);
  }

  /// <inheritdoc />
  protected override void Down(MigrationBuilder migrationBuilder) {
    migrationBuilder.DropColumn(
        name: "display_name",
        schema: "identity",
        table: "users");
  }
}