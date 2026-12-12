using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ESPORTSNews.Migrations
{
    /// <inheritdoc />
    public partial class ArenaGroupStage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AdvancePerGroup",
                table: "ArenaTournaments",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "GroupCount",
                table: "ArenaTournaments",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "PlayoffFormat",
                table: "ArenaTournaments",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "GroupNo",
                table: "ArenaMatches",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "GroupNo",
                table: "ArenaEntries",
                type: "int",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AdvancePerGroup",
                table: "ArenaTournaments");

            migrationBuilder.DropColumn(
                name: "GroupCount",
                table: "ArenaTournaments");

            migrationBuilder.DropColumn(
                name: "PlayoffFormat",
                table: "ArenaTournaments");

            migrationBuilder.DropColumn(
                name: "GroupNo",
                table: "ArenaMatches");

            migrationBuilder.DropColumn(
                name: "GroupNo",
                table: "ArenaEntries");
        }
    }
}
