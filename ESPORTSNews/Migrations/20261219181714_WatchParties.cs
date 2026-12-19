using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ESPORTSNews.Migrations
{
    /// <inheritdoc />
    public partial class WatchParties : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "WatchParties",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Title = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    GameId = table.Column<int>(type: "int", nullable: true),
                    MatchId = table.Column<int>(type: "int", nullable: true),
                    Platform = table.Column<int>(type: "int", nullable: false),
                    Channel = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    StreamerName = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    CoverUrl = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    StartsAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EndsAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsPublished = table.Column<bool>(type: "bit", nullable: false),
                    CancelledAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ParticipationPoints = table.Column<int>(type: "int", nullable: false),
                    StartedPostAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SettledAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    PostId = table.Column<int>(type: "int", nullable: true),
                    CreatedById = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WatchParties", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WatchParties_Games_GameId",
                        column: x => x.GameId,
                        principalTable: "Games",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_WatchParties_Matches_MatchId",
                        column: x => x.MatchId,
                        principalTable: "Matches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "WatchMessages",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    WatchPartyId = table.Column<int>(type: "int", nullable: false),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    Body = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedById = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WatchMessages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WatchMessages_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_WatchMessages_WatchParties_WatchPartyId",
                        column: x => x.WatchPartyId,
                        principalTable: "WatchParties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "WatchPredictions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    WatchPartyId = table.Column<int>(type: "int", nullable: false),
                    Question = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Option1 = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Option2 = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Option3 = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    Option4 = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    OpensAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ClosesAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Points = table.Column<int>(type: "int", nullable: false),
                    Correct = table.Column<int>(type: "int", nullable: true),
                    ResolvedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CancelledAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WatchPredictions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WatchPredictions_WatchParties_WatchPartyId",
                        column: x => x.WatchPartyId,
                        principalTable: "WatchParties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "WatchPresences",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    WatchPartyId = table.Column<int>(type: "int", nullable: false),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    Seconds = table.Column<int>(type: "int", nullable: false),
                    Messages = table.Column<int>(type: "int", nullable: false),
                    FirstSeenAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    LastPingAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Qualified = table.Column<bool>(type: "bit", nullable: false),
                    PointsAwarded = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WatchPresences", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WatchPresences_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_WatchPresences_WatchParties_WatchPartyId",
                        column: x => x.WatchPartyId,
                        principalTable: "WatchParties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "WatchReminders",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    WatchPartyId = table.Column<int>(type: "int", nullable: false),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    NotifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WatchReminders", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WatchReminders_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_WatchReminders_WatchParties_WatchPartyId",
                        column: x => x.WatchPartyId,
                        principalTable: "WatchParties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "WatchPredictionPicks",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    WatchPredictionId = table.Column<int>(type: "int", nullable: false),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    Choice = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    PointsAwarded = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WatchPredictionPicks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WatchPredictionPicks_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_WatchPredictionPicks_WatchPredictions_WatchPredictionId",
                        column: x => x.WatchPredictionId,
                        principalTable: "WatchPredictions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WatchMessages_UserId_CreatedAt",
                table: "WatchMessages",
                columns: new[] { "UserId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_WatchMessages_WatchPartyId_Id",
                table: "WatchMessages",
                columns: new[] { "WatchPartyId", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_WatchParties_GameId",
                table: "WatchParties",
                column: "GameId");

            migrationBuilder.CreateIndex(
                name: "IX_WatchParties_IsPublished_StartsAt",
                table: "WatchParties",
                columns: new[] { "IsPublished", "StartsAt" });

            migrationBuilder.CreateIndex(
                name: "IX_WatchParties_MatchId",
                table: "WatchParties",
                column: "MatchId");

            migrationBuilder.CreateIndex(
                name: "IX_WatchPredictionPicks_UserId",
                table: "WatchPredictionPicks",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_WatchPredictionPicks_WatchPredictionId_UserId",
                table: "WatchPredictionPicks",
                columns: new[] { "WatchPredictionId", "UserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WatchPredictions_WatchPartyId_OpensAt",
                table: "WatchPredictions",
                columns: new[] { "WatchPartyId", "OpensAt" });

            migrationBuilder.CreateIndex(
                name: "IX_WatchPresences_UserId_Qualified",
                table: "WatchPresences",
                columns: new[] { "UserId", "Qualified" });

            migrationBuilder.CreateIndex(
                name: "IX_WatchPresences_WatchPartyId_UserId",
                table: "WatchPresences",
                columns: new[] { "WatchPartyId", "UserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WatchReminders_UserId",
                table: "WatchReminders",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_WatchReminders_WatchPartyId_UserId",
                table: "WatchReminders",
                columns: new[] { "WatchPartyId", "UserId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "WatchMessages");

            migrationBuilder.DropTable(
                name: "WatchPredictionPicks");

            migrationBuilder.DropTable(
                name: "WatchPresences");

            migrationBuilder.DropTable(
                name: "WatchReminders");

            migrationBuilder.DropTable(
                name: "WatchPredictions");

            migrationBuilder.DropTable(
                name: "WatchParties");
        }
    }
}
