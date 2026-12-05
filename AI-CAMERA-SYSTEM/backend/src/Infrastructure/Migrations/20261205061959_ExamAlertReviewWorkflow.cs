using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AiCameraSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ExamAlertReviewWorkflow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "exam_room_id",
                table: "alerts",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "exam_room_name",
                table: "alerts",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "exam_session_id",
                table: "alerts",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "exam_alert_reviews",
                columns: table => new
                {
                    AlertId = table.Column<Guid>(type: "uuid", nullable: false),
                    ReviewerId = table.Column<Guid>(type: "uuid", nullable: false),
                    ReviewerName = table.Column<string>(type: "text", nullable: false),
                    Verdict = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    ReviewedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_exam_alert_reviews", x => new { x.AlertId, x.ReviewerId });
                    table.ForeignKey(
                        name: "FK_exam_alert_reviews_alerts_AlertId",
                        column: x => x.AlertId,
                        principalTable: "alerts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "exam_camera_assignments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CameraId = table.Column<Guid>(type: "uuid", nullable: false),
                    RoomId = table.Column<Guid>(type: "uuid", nullable: false),
                    LinkedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UnlinkedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_exam_camera_assignments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_exam_camera_assignments_cameras_CameraId",
                        column: x => x.CameraId,
                        principalTable: "cameras",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_exam_camera_assignments_exam_rooms_RoomId",
                        column: x => x.RoomId,
                        principalTable: "exam_rooms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_alerts_exam_session_id",
                table: "alerts",
                column: "exam_session_id");

            migrationBuilder.CreateIndex(
                name: "IX_exam_camera_assignments_CameraId",
                table: "exam_camera_assignments",
                column: "CameraId",
                unique: true,
                filter: "\"UnlinkedAt\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_exam_camera_assignments_CameraId_LinkedAt",
                table: "exam_camera_assignments",
                columns: new[] { "CameraId", "LinkedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_exam_camera_assignments_RoomId",
                table: "exam_camera_assignments",
                column: "RoomId");

            migrationBuilder.Sql("""
                INSERT INTO exam_camera_assignments ("Id", "CameraId", "RoomId", "LinkedAt")
                SELECT gen_random_uuid(), id, exam_room_id, CURRENT_TIMESTAMP
                FROM cameras WHERE exam_room_id IS NOT NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "exam_alert_reviews");

            migrationBuilder.DropTable(
                name: "exam_camera_assignments");

            migrationBuilder.DropIndex(
                name: "IX_alerts_exam_session_id",
                table: "alerts");

            migrationBuilder.DropColumn(
                name: "exam_room_id",
                table: "alerts");

            migrationBuilder.DropColumn(
                name: "exam_room_name",
                table: "alerts");

            migrationBuilder.DropColumn(
                name: "exam_session_id",
                table: "alerts");
        }
    }
}
