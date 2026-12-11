using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ESPORTSNews.Migrations
{
    /// <inheritdoc />
    public partial class ArenaTournaments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ArenaTournaments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GameId = table.Column<int>(type: "int", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Slug = table.Column<string>(type: "nvarchar(90)", maxLength: 90, nullable: false),
                    Rules = table.Column<string>(type: "nvarchar(max)", maxLength: 8000, nullable: true),
                    Kind = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    Format = table.Column<int>(type: "int", nullable: false),
                    HasPrize = table.Column<bool>(type: "bit", nullable: false),
                    PrizeText = table.Column<string>(type: "nvarchar(600)", maxLength: 600, nullable: true),
                    PrizeImage = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    MaxTeams = table.Column<int>(type: "int", nullable: false),
                    TeamSize = table.Column<int>(type: "int", nullable: false),
                    MaxSubstitutes = table.Column<int>(type: "int", nullable: false),
                    BestOf = table.Column<int>(type: "int", nullable: false),
                    SemiFinalBestOf = table.Column<int>(type: "int", nullable: false),
                    FinalBestOf = table.Column<int>(type: "int", nullable: false),
                    Region = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    StartsAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RegistrationClosesAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedById = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    StartedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    FinishedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ChampionEntryId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ArenaTournaments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ArenaTournaments_Games_GameId",
                        column: x => x.GameId,
                        principalTable: "Games",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ArenaTournaments_Users_CreatedById",
                        column: x => x.CreatedById,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ArenaEntries",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TournamentId = table.Column<int>(type: "int", nullable: false),
                    SquadId = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Tag = table.Column<string>(type: "nvarchar(6)", maxLength: 6, nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    Seed = table.Column<int>(type: "int", nullable: true),
                    RegisteredById = table.Column<int>(type: "int", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ArenaEntries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ArenaEntries_ArenaTournaments_TournamentId",
                        column: x => x.TournamentId,
                        principalTable: "ArenaTournaments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ArenaEntries_Squads_SquadId",
                        column: x => x.SquadId,
                        principalTable: "Squads",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ArenaEntryPlayers",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EntryId = table.Column<int>(type: "int", nullable: false),
                    TournamentId = table.Column<int>(type: "int", nullable: false),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    InGameName = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    IsSubstitute = table.Column<bool>(type: "bit", nullable: false),
                    IsCaptain = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ArenaEntryPlayers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ArenaEntryPlayers_ArenaEntries_EntryId",
                        column: x => x.EntryId,
                        principalTable: "ArenaEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ArenaEntryPlayers_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ArenaMatches",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TournamentId = table.Column<int>(type: "int", nullable: false),
                    Round = table.Column<int>(type: "int", nullable: false),
                    Position = table.Column<int>(type: "int", nullable: false),
                    Entry1Id = table.Column<int>(type: "int", nullable: true),
                    Entry2Id = table.Column<int>(type: "int", nullable: true),
                    BestOf = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    Score1 = table.Column<int>(type: "int", nullable: true),
                    Score2 = table.Column<int>(type: "int", nullable: true),
                    WinnerEntryId = table.Column<int>(type: "int", nullable: true),
                    IsBye = table.Column<bool>(type: "bit", nullable: false),
                    IsForfeit = table.Column<bool>(type: "bit", nullable: false),
                    LobbyInfo = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    ReadyAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CompletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DisputeNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    DisputedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    AdminNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ResolvedById = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ArenaMatches", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ArenaMatches_ArenaEntries_Entry1Id",
                        column: x => x.Entry1Id,
                        principalTable: "ArenaEntries",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ArenaMatches_ArenaEntries_Entry2Id",
                        column: x => x.Entry2Id,
                        principalTable: "ArenaEntries",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ArenaMatches_ArenaTournaments_TournamentId",
                        column: x => x.TournamentId,
                        principalTable: "ArenaTournaments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ArenaScoreReports",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MatchId = table.Column<int>(type: "int", nullable: false),
                    EntryId = table.Column<int>(type: "int", nullable: false),
                    ReportedById = table.Column<int>(type: "int", nullable: false),
                    Score1 = table.Column<int>(type: "int", nullable: false),
                    Score2 = table.Column<int>(type: "int", nullable: false),
                    Screenshot = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    Note = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ArenaScoreReports", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ArenaScoreReports_ArenaMatches_MatchId",
                        column: x => x.MatchId,
                        principalTable: "ArenaMatches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ArenaScoreReports_Users_ReportedById",
                        column: x => x.ReportedById,
                        principalTable: "Users",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_ArenaEntries_SquadId",
                table: "ArenaEntries",
                column: "SquadId");

            migrationBuilder.CreateIndex(
                name: "IX_ArenaEntries_TournamentId_SquadId",
                table: "ArenaEntries",
                columns: new[] { "TournamentId", "SquadId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ArenaEntries_TournamentId_Status",
                table: "ArenaEntries",
                columns: new[] { "TournamentId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_ArenaEntryPlayers_EntryId",
                table: "ArenaEntryPlayers",
                column: "EntryId");

            migrationBuilder.CreateIndex(
                name: "IX_ArenaEntryPlayers_TournamentId_UserId",
                table: "ArenaEntryPlayers",
                columns: new[] { "TournamentId", "UserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ArenaEntryPlayers_UserId",
                table: "ArenaEntryPlayers",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_ArenaMatches_Entry1Id",
                table: "ArenaMatches",
                column: "Entry1Id");

            migrationBuilder.CreateIndex(
                name: "IX_ArenaMatches_Entry2Id",
                table: "ArenaMatches",
                column: "Entry2Id");

            migrationBuilder.CreateIndex(
                name: "IX_ArenaMatches_Status",
                table: "ArenaMatches",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_ArenaMatches_TournamentId_Round_Position",
                table: "ArenaMatches",
                columns: new[] { "TournamentId", "Round", "Position" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ArenaScoreReports_MatchId_EntryId",
                table: "ArenaScoreReports",
                columns: new[] { "MatchId", "EntryId" });

            migrationBuilder.CreateIndex(
                name: "IX_ArenaScoreReports_ReportedById",
                table: "ArenaScoreReports",
                column: "ReportedById");

            migrationBuilder.CreateIndex(
                name: "IX_ArenaTournaments_CreatedById",
                table: "ArenaTournaments",
                column: "CreatedById");

            migrationBuilder.CreateIndex(
                name: "IX_ArenaTournaments_GameId",
                table: "ArenaTournaments",
                column: "GameId");

            migrationBuilder.CreateIndex(
                name: "IX_ArenaTournaments_Status_StartsAt",
                table: "ArenaTournaments",
                columns: new[] { "Status", "StartsAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ArenaEntryPlayers");

            migrationBuilder.DropTable(
                name: "ArenaScoreReports");

            migrationBuilder.DropTable(
                name: "ArenaMatches");

            migrationBuilder.DropTable(
                name: "ArenaEntries");

            migrationBuilder.DropTable(
                name: "ArenaTournaments");
        }
    }
}
