using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ESPORTSNews.Migrations
{
    /// <inheritdoc />
    public partial class ArenaCheckInVeto : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CheckInMinutes",
                table: "ArenaTournaments",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "MapPool",
                table: "ArenaTournaments",
                type: "nvarchar(400)",
                maxLength: 400,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "MapVeto",
                table: "ArenaTournaments",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "VetoTurnSeconds",
                table: "ArenaTournaments",
                type: "int",
                nullable: false,
                defaultValue: 60);

            migrationBuilder.AddColumn<DateTime>(
                name: "CheckIn1At",
                table: "ArenaMatches",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CheckIn2At",
                table: "ArenaMatches",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CheckInDeadline",
                table: "ArenaMatches",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "VetoDeadline",
                table: "ArenaMatches",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "VetoDone",
                table: "ArenaMatches",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "ArenaVetoSteps",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MatchId = table.Column<int>(type: "int", nullable: false),
                    Step = table.Column<int>(type: "int", nullable: false),
                    Kind = table.Column<int>(type: "int", nullable: false),
                    EntryId = table.Column<int>(type: "int", nullable: true),
                    Map = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Side = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: true),
                    IsAuto = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ArenaVetoSteps", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ArenaVetoSteps_ArenaMatches_MatchId",
                        column: x => x.MatchId,
                        principalTable: "ArenaMatches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ArenaVetoSteps_MatchId_Step",
                table: "ArenaVetoSteps",
                columns: new[] { "MatchId", "Step" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ArenaVetoSteps");

            migrationBuilder.DropColumn(
                name: "CheckInMinutes",
                table: "ArenaTournaments");

            migrationBuilder.DropColumn(
                name: "MapPool",
                table: "ArenaTournaments");

            migrationBuilder.DropColumn(
                name: "MapVeto",
                table: "ArenaTournaments");

            migrationBuilder.DropColumn(
                name: "VetoTurnSeconds",
                table: "ArenaTournaments");

            migrationBuilder.DropColumn(
                name: "CheckIn1At",
                table: "ArenaMatches");

            migrationBuilder.DropColumn(
                name: "CheckIn2At",
                table: "ArenaMatches");

            migrationBuilder.DropColumn(
                name: "CheckInDeadline",
                table: "ArenaMatches");

            migrationBuilder.DropColumn(
                name: "VetoDeadline",
                table: "ArenaMatches");

            migrationBuilder.DropColumn(
                name: "VetoDone",
                table: "ArenaMatches");
        }
    }
}
