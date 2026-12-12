using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ESPORTSNews.Migrations
{
    /// <inheritdoc />
    public partial class ArenaSoloAndGoals : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Squads_GameId_Name",
                table: "Squads");

            migrationBuilder.AddColumn<bool>(
                name: "IsSolo",
                table: "Squads",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "ScoreMode",
                table: "ArenaTournaments",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "TwoLegs",
                table: "ArenaTournaments",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "Leg1Score1",
                table: "ArenaScoreReports",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Leg1Score2",
                table: "ArenaScoreReports",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Pen1",
                table: "ArenaScoreReports",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Pen2",
                table: "ArenaScoreReports",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Leg1Score1",
                table: "ArenaMatches",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Leg1Score2",
                table: "ArenaMatches",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Pen1",
                table: "ArenaMatches",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Pen2",
                table: "ArenaMatches",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Squads_GameId_Name",
                table: "Squads",
                columns: new[] { "GameId", "Name" },
                unique: true,
                filter: "[DisbandedAt] IS NULL AND [IsSolo] = 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Squads_GameId_Name",
                table: "Squads");

            migrationBuilder.DropColumn(
                name: "IsSolo",
                table: "Squads");

            migrationBuilder.DropColumn(
                name: "ScoreMode",
                table: "ArenaTournaments");

            migrationBuilder.DropColumn(
                name: "TwoLegs",
                table: "ArenaTournaments");

            migrationBuilder.DropColumn(
                name: "Leg1Score1",
                table: "ArenaScoreReports");

            migrationBuilder.DropColumn(
                name: "Leg1Score2",
                table: "ArenaScoreReports");

            migrationBuilder.DropColumn(
                name: "Pen1",
                table: "ArenaScoreReports");

            migrationBuilder.DropColumn(
                name: "Pen2",
                table: "ArenaScoreReports");

            migrationBuilder.DropColumn(
                name: "Leg1Score1",
                table: "ArenaMatches");

            migrationBuilder.DropColumn(
                name: "Leg1Score2",
                table: "ArenaMatches");

            migrationBuilder.DropColumn(
                name: "Pen1",
                table: "ArenaMatches");

            migrationBuilder.DropColumn(
                name: "Pen2",
                table: "ArenaMatches");

            migrationBuilder.CreateIndex(
                name: "IX_Squads_GameId_Name",
                table: "Squads",
                columns: new[] { "GameId", "Name" },
                unique: true,
                filter: "[DisbandedAt] IS NULL");
        }
    }
}
