using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ESPORTSNews.Migrations
{
    /// <inheritdoc />
    public partial class ArenaPredictionStakes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "PredictionMultiplier",
                table: "ArenaTournaments",
                type: "int",
                nullable: false,
                defaultValue: 2);

            migrationBuilder.AddColumn<int>(
                name: "Payout",
                table: "ArenaPredictions",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Stake",
                table: "ArenaPredictions",
                type: "int",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PredictionMultiplier",
                table: "ArenaTournaments");

            migrationBuilder.DropColumn(
                name: "Payout",
                table: "ArenaPredictions");

            migrationBuilder.DropColumn(
                name: "Stake",
                table: "ArenaPredictions");
        }
    }
}
