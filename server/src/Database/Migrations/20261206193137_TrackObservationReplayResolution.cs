using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Metaspesa.Database.Migrations;

/// <inheritdoc />
public partial class TrackObservationReplayResolution : Migration {
  /// <inheritdoc />
  protected override void Up(MigrationBuilder migrationBuilder) {
    migrationBuilder.DropIndex(
        name: "idx_quarantine_attempt",
        schema: "market",
        table: "observation_quarantine_incidents");

    migrationBuilder.DropColumn(
        name: "attempt_id",
        schema: "market",
        table: "observation_quarantine_incidents");

    migrationBuilder.DropColumn(
        name: "created_at",
        schema: "market",
        table: "observation_quarantine_incidents");

    migrationBuilder.AddColumn<DateTimeOffset>(
        name: "replay_time",
        schema: "market",
        table: "observation_quarantine_incidents",
        type: "timestamp with time zone",
        nullable: true,
        comment: "Time of the latest completed replay; null before the first replay");

    migrationBuilder.AddColumn<DateTimeOffset>(
        name: "resolved_at",
        schema: "market",
        table: "observation_quarantine_incidents",
        type: "timestamp with time zone",
        nullable: true,
        comment: "Time of successful resolution; null while unresolved");

    migrationBuilder.CreateIndex(
        name: "idx_quarantine_unresolved_observed_on",
        schema: "market",
        table: "observation_quarantine_incidents",
        column: "observed_on",
        filter: "resolved_at IS NULL");
  }

  /// <inheritdoc />
  protected override void Down(MigrationBuilder migrationBuilder) {
    migrationBuilder.DropIndex(
        name: "idx_quarantine_unresolved_observed_on",
        schema: "market",
        table: "observation_quarantine_incidents");

    migrationBuilder.DropColumn(
        name: "replay_time",
        schema: "market",
        table: "observation_quarantine_incidents");

    migrationBuilder.DropColumn(
        name: "resolved_at",
        schema: "market",
        table: "observation_quarantine_incidents");

    migrationBuilder.AddColumn<Guid>(
        name: "attempt_id",
        schema: "market",
        table: "observation_quarantine_incidents",
        type: "uuid",
        nullable: false,
        defaultValue: Guid.Empty,
        comment: "Shared by incidents submitted in the same failure batch");

    migrationBuilder.AddColumn<DateTimeOffset>(
        name: "created_at",
        schema: "market",
        table: "observation_quarantine_incidents",
        type: "timestamp with time zone",
        nullable: false,
        defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

    migrationBuilder.CreateIndex(
        name: "idx_quarantine_attempt",
        schema: "market",
        table: "observation_quarantine_incidents",
        column: "attempt_id");
  }
}