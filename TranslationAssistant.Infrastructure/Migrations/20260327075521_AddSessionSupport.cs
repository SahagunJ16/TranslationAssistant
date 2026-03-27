using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TranslationAssistant.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddSessionSupport : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "SessionId",
                table: "HistoryEntries",
                type: "TEXT",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.CreateTable(
                name: "Sessions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    StartedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    EndedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Sessions", x => x.Id);
                });

            // Data migration: Create a default session ONLY if there are existing history entries
            var defaultSessionId = Guid.NewGuid();
            var defaultSessionStartedAt = DateTime.UtcNow;

            migrationBuilder.Sql($@"
                INSERT INTO Sessions (Id, Name, StartedAt, EndedAt, IsActive)
                SELECT '{defaultSessionId}', 'Default Session', '{defaultSessionStartedAt:yyyy-MM-dd HH:mm:ss}', NULL, 1
                WHERE EXISTS (SELECT 1 FROM HistoryEntries);
            ");

            migrationBuilder.Sql($@"
                UPDATE HistoryEntries
                SET SessionId = '{defaultSessionId}'
                WHERE SessionId = '00000000-0000-0000-0000-000000000000'
                AND EXISTS (SELECT 1 FROM Sessions WHERE Id = '{defaultSessionId}');
            ");

            migrationBuilder.CreateIndex(
                name: "IX_HistoryEntries_SessionId",
                table: "HistoryEntries",
                column: "SessionId");

            migrationBuilder.AddForeignKey(
                name: "FK_HistoryEntries_Sessions_SessionId",
                table: "HistoryEntries",
                column: "SessionId",
                principalTable: "Sessions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_HistoryEntries_Sessions_SessionId",
                table: "HistoryEntries");

            migrationBuilder.DropTable(
                name: "Sessions");

            migrationBuilder.DropIndex(
                name: "IX_HistoryEntries_SessionId",
                table: "HistoryEntries");

            migrationBuilder.DropColumn(
                name: "SessionId",
                table: "HistoryEntries");
        }
    }
}
