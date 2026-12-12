using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ESPORTSNews.Migrations
{
    /// <inheritdoc />
    public partial class ArenaDoubleElimination : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ArenaMatches_TournamentId_Round_Position",
                table: "ArenaMatches");

            migrationBuilder.AddColumn<bool>(
                name: "GrandFinalReset",
                table: "ArenaTournaments",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "Bracket",
                table: "ArenaMatches",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "LoserToMatchId",
                table: "ArenaMatches",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "LoserToSlot",
                table: "ArenaMatches",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "WinnerToMatchId",
                table: "ArenaMatches",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "WinnerToSlot",
                table: "ArenaMatches",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ArenaMatches_TournamentId_Bracket_Round_Position",
                table: "ArenaMatches",
                columns: new[] { "TournamentId", "Bracket", "Round", "Position" },
                unique: true);

            // Mevcut tek eleme maçlarının kazanan yönlendirmesini doldur (sonraki tur, yarı konum).
            migrationBuilder.Sql(@"UPDATE m SET m.WinnerToMatchId = n.Id, m.WinnerToSlot = (m.Position % 2) + 1
FROM ArenaMatches m JOIN ArenaMatches n ON n.TournamentId = m.TournamentId AND n.Round = m.Round + 1 AND n.Position = m.Position / 2");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ArenaMatches_TournamentId_Bracket_Round_Position",
                table: "ArenaMatches");

            migrationBuilder.DropColumn(
                name: "GrandFinalReset",
                table: "ArenaTournaments");

            migrationBuilder.DropColumn(
                name: "Bracket",
                table: "ArenaMatches");

            migrationBuilder.DropColumn(
                name: "LoserToMatchId",
                table: "ArenaMatches");

            migrationBuilder.DropColumn(
                name: "LoserToSlot",
                table: "ArenaMatches");

            migrationBuilder.DropColumn(
                name: "WinnerToMatchId",
                table: "ArenaMatches");

            migrationBuilder.DropColumn(
                name: "WinnerToSlot",
                table: "ArenaMatches");

            migrationBuilder.CreateIndex(
                name: "IX_ArenaMatches_TournamentId_Round_Position",
                table: "ArenaMatches",
                columns: new[] { "TournamentId", "Round", "Position" },
                unique: true);
        }
    }
}
