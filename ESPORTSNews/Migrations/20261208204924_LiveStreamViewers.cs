using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ESPORTSNews.Migrations
{
    /// <inheritdoc />
    public partial class LiveStreamViewers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DisplayName",
                table: "Streams",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "GameId",
                table: "Streams",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "LinkSource",
                table: "Streams",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "StartedAt",
                table: "Streams",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Tags",
                table: "Streams",
                type: "nvarchar(512)",
                maxLength: 512,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ThumbnailUrl",
                table: "Streams",
                type: "nvarchar(512)",
                maxLength: 512,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "GameViewerSnapshots",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GameId = table.Column<int>(type: "int", nullable: false),
                    Platform = table.Column<int>(type: "int", nullable: false),
                    CapturedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ViewerCount = table.Column<int>(type: "int", nullable: false),
                    StreamCount = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GameViewerSnapshots", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GameViewerSnapshots_Games_GameId",
                        column: x => x.GameId,
                        principalTable: "Games",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Streams_GameId",
                table: "Streams",
                column: "GameId");

            migrationBuilder.CreateIndex(
                name: "IX_Streams_IsLive_GameId_ViewerCount",
                table: "Streams",
                columns: new[] { "IsLive", "GameId", "ViewerCount" });

            migrationBuilder.CreateIndex(
                name: "IX_GameViewerSnapshots_GameId_CapturedAt",
                table: "GameViewerSnapshots",
                columns: new[] { "GameId", "CapturedAt" });

            migrationBuilder.AddForeignKey(
                name: "FK_Streams_Games_GameId",
                table: "Streams",
                column: "GameId",
                principalTable: "Games",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Streams_Games_GameId",
                table: "Streams");

            migrationBuilder.DropTable(
                name: "GameViewerSnapshots");

            migrationBuilder.DropIndex(
                name: "IX_Streams_GameId",
                table: "Streams");

            migrationBuilder.DropIndex(
                name: "IX_Streams_IsLive_GameId_ViewerCount",
                table: "Streams");

            migrationBuilder.DropColumn(
                name: "DisplayName",
                table: "Streams");

            migrationBuilder.DropColumn(
                name: "GameId",
                table: "Streams");

            migrationBuilder.DropColumn(
                name: "LinkSource",
                table: "Streams");

            migrationBuilder.DropColumn(
                name: "StartedAt",
                table: "Streams");

            migrationBuilder.DropColumn(
                name: "Tags",
                table: "Streams");

            migrationBuilder.DropColumn(
                name: "ThumbnailUrl",
                table: "Streams");
        }
    }
}
