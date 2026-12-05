using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AiCameraSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ExamScheduling : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "exam_room_id",
                table: "cameras",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "exam_rooms",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_exam_rooms", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "exam_sessions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RoomId = table.Column<Guid>(type: "uuid", nullable: false),
                    Subject = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    StartsAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    EndsAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_exam_sessions", x => x.Id);
                    table.CheckConstraint("ck_exam_session_times", "\"StartsAt\" < \"EndsAt\"");
                    table.ForeignKey(
                        name: "FK_exam_sessions_exam_rooms_RoomId",
                        column: x => x.RoomId,
                        principalTable: "exam_rooms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "exam_assignments",
                columns: table => new
                {
                    SessionId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_exam_assignments", x => new { x.SessionId, x.UserId });
                    table.ForeignKey(
                        name: "FK_exam_assignments_exam_sessions_SessionId",
                        column: x => x.SessionId,
                        principalTable: "exam_sessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_exam_assignments_users_UserId",
                        column: x => x.UserId,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_cameras_exam_room_id",
                table: "cameras",
                column: "exam_room_id");

            migrationBuilder.CreateIndex(
                name: "IX_exam_assignments_UserId",
                table: "exam_assignments",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_exam_rooms_Name",
                table: "exam_rooms",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_exam_sessions_RoomId",
                table: "exam_sessions",
                column: "RoomId");

            migrationBuilder.AddForeignKey(
                name: "FK_cameras_exam_rooms_exam_room_id",
                table: "cameras",
                column: "exam_room_id",
                principalTable: "exam_rooms",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.Sql("""
                CREATE EXTENSION IF NOT EXISTS btree_gist;
                ALTER TABLE exam_sessions ADD CONSTRAINT ex_exam_session_room_time
                EXCLUDE USING gist ("RoomId" WITH =, tstzrange("StartsAt", "EndsAt", '[)') WITH &&);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_cameras_exam_rooms_exam_room_id",
                table: "cameras");

            migrationBuilder.DropTable(
                name: "exam_assignments");

            migrationBuilder.DropTable(
                name: "exam_sessions");

            migrationBuilder.DropTable(
                name: "exam_rooms");

            migrationBuilder.DropIndex(
                name: "IX_cameras_exam_room_id",
                table: "cameras");

            migrationBuilder.DropColumn(
                name: "exam_room_id",
                table: "cameras");
        }
    }
}
