using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ESPORTSNews.Migrations
{
    /// <inheritdoc />
    public partial class RemoveLiquipedia : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Liquipedia artık kullanılmıyor: ondan gelen kadro kayıtlarını, eşleştirmeleri ve yalnızca
            // Liquipedia'dan gelmiş (başka kadroda olmayan) kişileri temizle. Provider/Source 2 = eski Liquipedia.
            migrationBuilder.Sql(@"
DELETE FROM RosterMemberships WHERE Source = 2;
DELETE FROM People
WHERE Id IN (SELECT EntityId FROM ExternalIds WHERE Provider = 2 AND EntityType = 3)
  AND Id NOT IN (SELECT PersonId FROM RosterMemberships)
  AND Id NOT IN (SELECT EntityId FROM ExternalIds WHERE Provider <> 2 AND EntityType = 3);
DELETE FROM ExternalIds WHERE Provider = 2;
UPDATE Teams SET RosterSyncedAt = NULL WHERE Id NOT IN (SELECT DISTINCT TeamId FROM RosterMemberships);");

            migrationBuilder.DropColumn(
                name: "LiquipediaSyncedAt",
                table: "Teams");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "LiquipediaSyncedAt",
                table: "Teams",
                type: "datetime2",
                nullable: true);
        }
    }
}
