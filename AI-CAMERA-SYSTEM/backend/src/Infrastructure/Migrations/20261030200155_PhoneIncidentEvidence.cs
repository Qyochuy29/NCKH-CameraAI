using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AiCameraSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class PhoneIncidentEvidence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "ended_at",
                table: "detections",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "last_seen_at",
                table: "detections",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "started_at",
                table: "detections",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "rtsp_url",
                table: "cameras",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AddColumn<Guid>(
                name: "owner_user_id",
                table: "cameras",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "source_key",
                table: "cameras",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "source_type",
                table: "cameras",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Rtsp");

            migrationBuilder.CreateIndex(
                name: "IX_detections_event_id",
                table: "detections",
                column: "event_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_cameras_owner_user_id_source_key",
                table: "cameras",
                columns: new[] { "owner_user_id", "source_key" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_cameras_users_owner_user_id",
                table: "cameras",
                column: "owner_user_id",
                principalTable: "users",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_cameras_users_owner_user_id",
                table: "cameras");

            migrationBuilder.DropIndex(
                name: "IX_detections_event_id",
                table: "detections");

            migrationBuilder.DropIndex(
                name: "IX_cameras_owner_user_id_source_key",
                table: "cameras");

            migrationBuilder.DropColumn(
                name: "ended_at",
                table: "detections");

            migrationBuilder.DropColumn(
                name: "last_seen_at",
                table: "detections");

            migrationBuilder.DropColumn(
                name: "started_at",
                table: "detections");

            migrationBuilder.DropColumn(
                name: "owner_user_id",
                table: "cameras");

            migrationBuilder.DropColumn(
                name: "source_key",
                table: "cameras");

            migrationBuilder.DropColumn(
                name: "source_type",
                table: "cameras");

            migrationBuilder.AlterColumn<string>(
                name: "rtsp_url",
                table: "cameras",
                type: "text",
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);
        }
    }
}
