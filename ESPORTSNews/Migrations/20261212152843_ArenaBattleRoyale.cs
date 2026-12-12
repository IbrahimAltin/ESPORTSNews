using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ESPORTSNews.Migrations
{
    /// <inheritdoc />
    public partial class ArenaBattleRoyale : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "BrGames",
                table: "ArenaTournaments",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "BrMap",
                table: "ArenaTournaments",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "KillPoints",
                table: "ArenaTournaments",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "PlacementPoints",
                table: "ArenaTournaments",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ArenaBrGames",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TournamentId = table.Column<int>(type: "int", nullable: false),
                    No = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    LobbyInfo = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    OpenedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ClosedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ArenaBrGames", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ArenaBrGames_ArenaTournaments_TournamentId",
                        column: x => x.TournamentId,
                        principalTable: "ArenaTournaments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ArenaBrResults",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GameId = table.Column<int>(type: "int", nullable: false),
                    EntryId = table.Column<int>(type: "int", nullable: false),
                    Placement = table.Column<int>(type: "int", nullable: false),
                    Kills = table.Column<int>(type: "int", nullable: false),
                    Points = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    Screenshot = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    Note = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    AdminNote = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    ReportedById = table.Column<int>(type: "int", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ReviewedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ArenaBrResults", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ArenaBrResults_ArenaBrGames_GameId",
                        column: x => x.GameId,
                        principalTable: "ArenaBrGames",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ArenaBrResults_ArenaEntries_EntryId",
                        column: x => x.EntryId,
                        principalTable: "ArenaEntries",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ArenaBrResults_Users_ReportedById",
                        column: x => x.ReportedById,
                        principalTable: "Users",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_ArenaBrGames_TournamentId_No",
                table: "ArenaBrGames",
                columns: new[] { "TournamentId", "No" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ArenaBrResults_EntryId",
                table: "ArenaBrResults",
                column: "EntryId");

            migrationBuilder.CreateIndex(
                name: "IX_ArenaBrResults_GameId_EntryId",
                table: "ArenaBrResults",
                columns: new[] { "GameId", "EntryId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ArenaBrResults_ReportedById",
                table: "ArenaBrResults",
                column: "ReportedById");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ArenaBrResults");

            migrationBuilder.DropTable(
                name: "ArenaBrGames");

            migrationBuilder.DropColumn(
                name: "BrGames",
                table: "ArenaTournaments");

            migrationBuilder.DropColumn(
                name: "BrMap",
                table: "ArenaTournaments");

            migrationBuilder.DropColumn(
                name: "KillPoints",
                table: "ArenaTournaments");

            migrationBuilder.DropColumn(
                name: "PlacementPoints",
                table: "ArenaTournaments");
        }
    }
}
