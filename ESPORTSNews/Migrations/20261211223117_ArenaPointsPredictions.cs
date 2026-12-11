using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ESPORTSNews.Migrations
{
    /// <inheritdoc />
    public partial class ArenaPointsPredictions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ChampionPoints",
                table: "ArenaTournaments",
                type: "int",
                nullable: false,
                defaultValue: 100);

            migrationBuilder.AddColumn<bool>(
                name: "PointsEnabled",
                table: "ArenaTournaments",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "PointsPerWin",
                table: "ArenaTournaments",
                type: "int",
                nullable: false,
                defaultValue: 10);

            migrationBuilder.AddColumn<int>(
                name: "PredictionPoints",
                table: "ArenaTournaments",
                type: "int",
                nullable: false,
                defaultValue: 5);

            migrationBuilder.AddColumn<bool>(
                name: "PredictionsEnabled",
                table: "ArenaTournaments",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "ArenaPredictions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MatchId = table.Column<int>(type: "int", nullable: false),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    EntryId = table.Column<int>(type: "int", nullable: false),
                    IsCorrect = table.Column<bool>(type: "bit", nullable: true),
                    Settled = table.Column<bool>(type: "bit", nullable: false),
                    PointsAwarded = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ArenaPredictions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ArenaPredictions_ArenaMatches_MatchId",
                        column: x => x.MatchId,
                        principalTable: "ArenaMatches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ArenaPredictions_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_ArenaPredictions_MatchId_UserId",
                table: "ArenaPredictions",
                columns: new[] { "MatchId", "UserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ArenaPredictions_UserId",
                table: "ArenaPredictions",
                column: "UserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ArenaPredictions");

            migrationBuilder.DropColumn(
                name: "ChampionPoints",
                table: "ArenaTournaments");

            migrationBuilder.DropColumn(
                name: "PointsEnabled",
                table: "ArenaTournaments");

            migrationBuilder.DropColumn(
                name: "PointsPerWin",
                table: "ArenaTournaments");

            migrationBuilder.DropColumn(
                name: "PredictionPoints",
                table: "ArenaTournaments");

            migrationBuilder.DropColumn(
                name: "PredictionsEnabled",
                table: "ArenaTournaments");
        }
    }
}
