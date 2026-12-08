using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Metaspesa.Database.Migrations;

/// <inheritdoc />
public partial class TrackLastObservedOn : Migration {
  /// <inheritdoc />
  protected override void Up(MigrationBuilder migrationBuilder) {
    migrationBuilder.AddColumn<DateOnly>(
        name: "last_observed_on",
        schema: "market",
        table: "product_formats",
        type: "date",
        nullable: true,
        comment: "Latest accepted observation date, including unchanged prices");

    migrationBuilder.Sql("""
            UPDATE market.product_formats AS format
            SET last_observed_on = (
                SELECT MAX(snapshot.observed_on)
                FROM market.price_snapshots AS snapshot
                WHERE snapshot.product_format_id = format.id);
            """);

    migrationBuilder.AlterColumn<DateOnly>(
        name: "last_observed_on",
        schema: "market",
        table: "product_formats",
        type: "date",
        nullable: false,
        comment: "Latest accepted observation date, including unchanged prices",
        oldClrType: typeof(DateOnly),
        oldType: "date",
        oldNullable: true,
        oldComment: "Latest accepted observation date, including unchanged prices");
  }

  /// <inheritdoc />
  protected override void Down(MigrationBuilder migrationBuilder) {
    migrationBuilder.DropColumn(
        name: "last_observed_on",
        schema: "market",
        table: "product_formats");
  }
}
