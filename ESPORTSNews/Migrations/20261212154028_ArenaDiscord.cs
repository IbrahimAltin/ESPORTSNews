using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ESPORTSNews.Migrations
{
    /// <inheritdoc />
    public partial class ArenaDiscord : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "DiscordAnnounce",
                table: "ArenaTournaments",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<int>(
                name: "DiscordState",
                table: "ArenaTournaments",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "DiscordWebhookUrl",
                table: "ArenaTournaments",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DiscordSentAt",
                table: "ArenaMatches",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DiscordSentAt",
                table: "ArenaBrGames",
                type: "datetime2",
                nullable: true);

            // Mevcut turnuvalar ve sonuçlar duyurulmuş sayılır: webhook eklenince eski olaylar Discord'a yığılmasın.
            migrationBuilder.Sql("UPDATE [ArenaTournaments] SET [DiscordState] = 7;");
            migrationBuilder.Sql("UPDATE [ArenaMatches] SET [DiscordSentAt] = SYSUTCDATETIME() WHERE [Status] = 4;");
            migrationBuilder.Sql("UPDATE [ArenaBrGames] SET [DiscordSentAt] = SYSUTCDATETIME() WHERE [Status] = 2;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DiscordAnnounce",
                table: "ArenaTournaments");

            migrationBuilder.DropColumn(
                name: "DiscordState",
                table: "ArenaTournaments");

            migrationBuilder.DropColumn(
                name: "DiscordWebhookUrl",
                table: "ArenaTournaments");

            migrationBuilder.DropColumn(
                name: "DiscordSentAt",
                table: "ArenaMatches");

            migrationBuilder.DropColumn(
                name: "DiscordSentAt",
                table: "ArenaBrGames");
        }
    }
}
