using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ESPORTSNews.Migrations
{
    /// <inheritdoc />
    public partial class ArenaTournamentPosts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ArenaTournamentId",
                table: "Posts",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Posts_ArenaTournamentId",
                table: "Posts",
                column: "ArenaTournamentId");

            migrationBuilder.AddForeignKey(
                name: "FK_Posts_ArenaTournaments_ArenaTournamentId",
                table: "Posts",
                column: "ArenaTournamentId",
                principalTable: "ArenaTournaments",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Posts_ArenaTournaments_ArenaTournamentId",
                table: "Posts");

            migrationBuilder.DropIndex(
                name: "IX_Posts_ArenaTournamentId",
                table: "Posts");

            migrationBuilder.DropColumn(
                name: "ArenaTournamentId",
                table: "Posts");
        }
    }
}
