using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Metaspesa.Database.Migrations;

/// <inheritdoc />
public partial class AddShoppingListAppearance : Migration {
  /// <inheritdoc />
  protected override void Up(MigrationBuilder migrationBuilder) {
    migrationBuilder.Sql("""
      ALTER TABLE shopping.shopping_lists ADD COLUMN icon text, ADD COLUMN color text;
      UPDATE shopping.shopping_lists SET icon = 'cart', color = 'green';
      ALTER TABLE shopping.shopping_lists ALTER COLUMN icon SET NOT NULL, ALTER COLUMN color SET NOT NULL;
      """);
  }

  /// <inheritdoc />
  protected override void Down(MigrationBuilder migrationBuilder) {
    migrationBuilder.DropColumn(
        name: "color",
        schema: "shopping",
        table: "shopping_lists");

    migrationBuilder.DropColumn(
        name: "icon",
        schema: "shopping",
        table: "shopping_lists");
  }
}