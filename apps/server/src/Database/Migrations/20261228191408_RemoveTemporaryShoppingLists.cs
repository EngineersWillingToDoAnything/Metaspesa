using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Metaspesa.Database.Migrations;

/// <inheritdoc />
public partial class RemoveTemporaryShoppingLists : Migration {
  /// <inheritdoc />
  protected override void Up(MigrationBuilder migrationBuilder) {
    migrationBuilder.Sql("""
      LOCK TABLE shopping.shopping_lists IN ACCESS EXCLUSIVE MODE;
      DO $$
      BEGIN
          IF EXISTS (
              SELECT 1 FROM shopping.shopping_lists
              WHERE is_temporary OR name IS NULL
          ) THEN
              RAISE EXCEPTION 'Name existing temporary shopping lists before migrating.';
          END IF;
      END;
      $$;
      """);

    migrationBuilder.DropCheckConstraint(
        name: "chk_saved_shopping_list_requires_name",
        schema: "shopping",
        table: "shopping_lists");

    migrationBuilder.DropCheckConstraint(
        name: "chk_shopping_list_temporary_cannot_be_soft_deleted",
        schema: "shopping",
        table: "shopping_lists");

    migrationBuilder.DropColumn(
        name: "is_temporary",
        schema: "shopping",
        table: "shopping_lists");

    migrationBuilder.AlterColumn<string>(
        name: "name",
        schema: "shopping",
        table: "shopping_lists",
        type: "text",
        nullable: false,
        oldClrType: typeof(string),
        oldType: "text",
        oldNullable: true);
  }

  /// <inheritdoc />
  protected override void Down(MigrationBuilder migrationBuilder) {
    migrationBuilder.AlterColumn<string>(
        name: "name",
        schema: "shopping",
        table: "shopping_lists",
        type: "text",
        nullable: true,
        oldClrType: typeof(string),
        oldType: "text");

    migrationBuilder.AddColumn<bool>(
        name: "is_temporary",
        schema: "shopping",
        table: "shopping_lists",
        type: "boolean",
        nullable: false,
        defaultValue: false);

    migrationBuilder.AddCheckConstraint(
        name: "chk_saved_shopping_list_requires_name",
        schema: "shopping",
        table: "shopping_lists",
        sql: "is_temporary = true OR name IS NOT NULL");

    migrationBuilder.AddCheckConstraint(
        name: "chk_shopping_list_temporary_cannot_be_soft_deleted",
        schema: "shopping",
        table: "shopping_lists",
        sql: "is_temporary = false OR deleted_at IS NULL");
  }
}