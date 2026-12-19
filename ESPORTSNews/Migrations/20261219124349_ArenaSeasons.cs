using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ESPORTSNews.Migrations
{
    /// <inheritdoc />
    public partial class ArenaSeasons : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "SeasonId",
                table: "ArenaTournaments",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ArenaSeasons",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GameId = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    Slug = table.Column<string>(type: "nvarchar(70)", maxLength: 70, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    StartsAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EndsAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsPublished = table.Column<bool>(type: "bit", nullable: false),
                    ParticipationPoints = table.Column<int>(type: "int", nullable: false),
                    WinPoints = table.Column<int>(type: "int", nullable: false),
                    RunnerUpPoints = table.Column<int>(type: "int", nullable: false),
                    ChampionPoints = table.Column<int>(type: "int", nullable: false),
                    FinalTeams = table.Column<int>(type: "int", nullable: false),
                    FinalTournamentId = table.Column<int>(type: "int", nullable: true),
                    CreatedById = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ArenaSeasons", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ArenaSeasons_Games_GameId",
                        column: x => x.GameId,
                        principalTable: "Games",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ArenaTournaments_SeasonId",
                table: "ArenaTournaments",
                column: "SeasonId");

            migrationBuilder.CreateIndex(
                name: "IX_ArenaSeasons_FinalTournamentId",
                table: "ArenaSeasons",
                column: "FinalTournamentId");

            migrationBuilder.CreateIndex(
                name: "IX_ArenaSeasons_GameId_StartsAt",
                table: "ArenaSeasons",
                columns: new[] { "GameId", "StartsAt" });

            migrationBuilder.AddForeignKey(
                name: "FK_ArenaTournaments_ArenaSeasons_SeasonId",
                table: "ArenaTournaments",
                column: "SeasonId",
                principalTable: "ArenaSeasons",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ArenaTournaments_ArenaSeasons_SeasonId",
                table: "ArenaTournaments");

            migrationBuilder.DropTable(
                name: "ArenaSeasons");

            migrationBuilder.DropIndex(
                name: "IX_ArenaTournaments_SeasonId",
                table: "ArenaTournaments");

            migrationBuilder.DropColumn(
                name: "SeasonId",
                table: "ArenaTournaments");
        }
    }
}
