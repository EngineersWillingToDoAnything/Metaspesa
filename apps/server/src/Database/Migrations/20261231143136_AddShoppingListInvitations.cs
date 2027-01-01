using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Metaspesa.Database.Migrations;

/// <inheritdoc />
public partial class AddShoppingListInvitations : Migration {
  private static readonly string[] RecipientListColumns = ["recipient_id", "list_id"];
  /// <inheritdoc />
  protected override void Up(MigrationBuilder migrationBuilder) {
    migrationBuilder.CreateTable(
        name: "shopping_list_invitations",
        schema: "shopping",
        columns: table => new {
          id = table.Column<Guid>(type: "uuid", nullable: false),
          list_id = table.Column<Guid>(type: "uuid", nullable: false),
          sender_id = table.Column<Guid>(type: "uuid", nullable: false),
          recipient_id = table.Column<Guid>(type: "uuid", nullable: false),
          expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
          status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
          seen = table.Column<bool>(type: "boolean", nullable: false)
        },
        constraints: table => {
          table.PrimaryKey("PK_shopping_list_invitations", x => x.id);
          table.ForeignKey(
                  name: "FK_shopping_list_invitations_shopping_lists_list_id",
                  column: x => x.list_id,
                  principalSchema: "shopping",
                  principalTable: "shopping_lists",
                  principalColumn: "id",
                  onDelete: ReferentialAction.Cascade);
          table.ForeignKey(
                  name: "FK_shopping_list_invitations_users_recipient_id",
                  column: x => x.recipient_id,
                  principalSchema: "identity",
                  principalTable: "users",
                  principalColumn: "uid",
                  onDelete: ReferentialAction.Cascade);
          table.ForeignKey(
                  name: "FK_shopping_list_invitations_users_sender_id",
                  column: x => x.sender_id,
                  principalSchema: "identity",
                  principalTable: "users",
                  principalColumn: "uid",
                  onDelete: ReferentialAction.Cascade);
        },
        comment: "Username invitations to co-own shopping lists and their recipient inbox state");

    migrationBuilder.CreateIndex(
        name: "IX_shopping_list_invitations_list_id",
        schema: "shopping",
        table: "shopping_list_invitations",
        column: "list_id");

    migrationBuilder.CreateIndex(
        name: "IX_shopping_list_invitations_recipient_id_list_id",
        schema: "shopping",
        table: "shopping_list_invitations",
        columns: RecipientListColumns);

    migrationBuilder.CreateIndex(
        name: "IX_shopping_list_invitations_sender_id",
        schema: "shopping",
        table: "shopping_list_invitations",
        column: "sender_id");
  }

  /// <inheritdoc />
  protected override void Down(MigrationBuilder migrationBuilder) {
    migrationBuilder.DropTable(
        name: "shopping_list_invitations",
        schema: "shopping");
  }
}