using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SiteEngine.Migrations
{
    /// <inheritdoc />
    public partial class SiteCalendars : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ScheduleDays_Sites_SiteId",
                table: "ScheduleDays");

            migrationBuilder.DropIndex(
                name: "IX_ScheduleDays_SiteId_Date",
                table: "ScheduleDays");

            migrationBuilder.AddColumn<Guid>(
                name: "CalendarId",
                table: "SiteContentItems",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CalendarId",
                table: "ScheduleDays",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.CreateTable(
                name: "SiteCalendars",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SiteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    TitlesOnly = table.Column<bool>(type: "bit", nullable: false),
                    SharedWithChildren = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SiteCalendars", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SiteCalendars_Sites_SiteId",
                        column: x => x.SiteId,
                        principalTable: "Sites",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "HiddenSharedCalendars",
                columns: table => new
                {
                    SiteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CalendarId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HiddenSharedCalendars", x => new { x.SiteId, x.CalendarId });
                    table.ForeignKey(
                        name: "FK_HiddenSharedCalendars_SiteCalendars_CalendarId",
                        column: x => x.CalendarId,
                        principalTable: "SiteCalendars",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_HiddenSharedCalendars_Sites_SiteId",
                        column: x => x.SiteId,
                        principalTable: "Sites",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            // Today's dates move into calendars (md/LaunchFocus.md, "The Calendar"):
            // 1. Every organization website (and any other with dates) gets its own
            //    calendar, named for its type ("PTA Calendar", as CalendarService.FirstName).
            migrationBuilder.Sql(@"
INSERT INTO SiteCalendars (Id, SiteId, Name, SortOrder, TitlesOnly, SharedWithChildren, CreatedAtUtc)
SELECT NEWID(), s.Id,
       COALESCE((SELECT TOP 1 CASE WHEN LEN(LTRIM(RTRIM(t.Name))) BETWEEN 1 AND 51 THEN LTRIM(RTRIM(t.Name)) + ' Calendar' END
                 FROM Organizations o JOIN OrganizationTypes t ON t.Id = o.OrganizationTypeId
                 WHERE o.SiteId = s.Id), 'Our calendar'),
       0, 0, 0, SYSDATETIMEOFFSET()
FROM Sites s
WHERE s.SiteType = 3
   OR EXISTS (SELECT 1 FROM SiteContentItems i WHERE i.SiteId = s.Id AND i.Kind IN (1, 2))
   OR EXISTS (SELECT 1 FROM ScheduleDays d WHERE d.SiteId = s.Id);
");
            // 2. Its posted events (2) and to-dos (1) go on it.
            migrationBuilder.Sql(@"
UPDATE i SET CalendarId = c.Id
FROM SiteContentItems i JOIN SiteCalendars c ON c.SiteId = i.SiteId AND c.SortOrder = 0
WHERE i.Kind IN (1, 2);
");
            // 3. Its schedule's days go on a second, titles-only calendar: an
            //    A/B Calendar when its labels are a rotation (A, B or 1 to 6), else "Schedule".
            migrationBuilder.Sql(@"
INSERT INTO SiteCalendars (Id, SiteId, Name, SortOrder, TitlesOnly, SharedWithChildren, CreatedAtUtc)
SELECT NEWID(), d.SiteId,
       CASE WHEN EXISTS (SELECT 1 FROM ScheduleDays x WHERE x.SiteId = d.SiteId AND LEN(x.Label) > 2) THEN 'Schedule' ELSE 'A/B Calendar' END,
       1, 1, 0, SYSDATETIMEOFFSET()
FROM (SELECT DISTINCT SiteId FROM ScheduleDays) d;

UPDATE d SET CalendarId = c.Id
FROM ScheduleDays d JOIN SiteCalendars c ON c.SiteId = d.SiteId AND c.SortOrder = 1;
");

            migrationBuilder.CreateIndex(
                name: "IX_SiteContentItems_CalendarId",
                table: "SiteContentItems",
                column: "CalendarId");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleDays_CalendarId_Date",
                table: "ScheduleDays",
                columns: new[] { "CalendarId", "Date" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleDays_SiteId",
                table: "ScheduleDays",
                column: "SiteId");

            migrationBuilder.CreateIndex(
                name: "IX_HiddenSharedCalendars_CalendarId",
                table: "HiddenSharedCalendars",
                column: "CalendarId");

            migrationBuilder.CreateIndex(
                name: "IX_SiteCalendars_SiteId",
                table: "SiteCalendars",
                column: "SiteId");

            migrationBuilder.AddForeignKey(
                name: "FK_ScheduleDays_SiteCalendars_CalendarId",
                table: "ScheduleDays",
                column: "CalendarId",
                principalTable: "SiteCalendars",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ScheduleDays_Sites_SiteId",
                table: "ScheduleDays",
                column: "SiteId",
                principalTable: "Sites",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_SiteContentItems_SiteCalendars_CalendarId",
                table: "SiteContentItems",
                column: "CalendarId",
                principalTable: "SiteCalendars",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ScheduleDays_SiteCalendars_CalendarId",
                table: "ScheduleDays");

            migrationBuilder.DropForeignKey(
                name: "FK_ScheduleDays_Sites_SiteId",
                table: "ScheduleDays");

            migrationBuilder.DropForeignKey(
                name: "FK_SiteContentItems_SiteCalendars_CalendarId",
                table: "SiteContentItems");

            migrationBuilder.DropTable(
                name: "HiddenSharedCalendars");

            migrationBuilder.DropTable(
                name: "SiteCalendars");

            migrationBuilder.DropIndex(
                name: "IX_SiteContentItems_CalendarId",
                table: "SiteContentItems");

            migrationBuilder.DropIndex(
                name: "IX_ScheduleDays_CalendarId_Date",
                table: "ScheduleDays");

            migrationBuilder.DropIndex(
                name: "IX_ScheduleDays_SiteId",
                table: "ScheduleDays");

            migrationBuilder.DropColumn(
                name: "CalendarId",
                table: "SiteContentItems");

            migrationBuilder.DropColumn(
                name: "CalendarId",
                table: "ScheduleDays");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleDays_SiteId_Date",
                table: "ScheduleDays",
                columns: new[] { "SiteId", "Date" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_ScheduleDays_Sites_SiteId",
                table: "ScheduleDays",
                column: "SiteId",
                principalTable: "Sites",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
