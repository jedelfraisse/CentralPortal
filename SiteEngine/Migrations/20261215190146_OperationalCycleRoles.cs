using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SiteEngine.Migrations
{
    /// <inheritdoc />
    public partial class OperationalCycleRoles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsOngoing",
                table: "TypeRoles",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "CycleLabelStyle",
                table: "OrganizationTypes",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "CycleName",
                table: "OrganizationTypes",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "CycleRepeatsYearly",
                table: "OrganizationTypes",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "CycleStartDay",
                table: "OrganizationTypes",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "CycleStartMonth",
                table: "OrganizationTypes",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<Guid>(
                name: "OperationalCycleId",
                table: "OrganizationRoles",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsOngoing",
                table: "CustomRoles",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationRoles_OperationalCycleId",
                table: "OrganizationRoles",
                column: "OperationalCycleId");

            migrationBuilder.AddForeignKey(
                name: "FK_OrganizationRoles_OperationalCycles_OperationalCycleId",
                table: "OrganizationRoles",
                column: "OperationalCycleId",
                principalTable: "OperationalCycles",
                principalColumn: "Id");

            // PTA runs on a school year starting July 1 that makes itself
            // each year (CycleService.EnsureRepeatingCyclesAsync at startup).
            migrationBuilder.Sql("""
                UPDATE OrganizationTypes
                SET CycleRepeatsYearly = 1, CycleName = N'School Year', CycleStartMonth = 7, CycleStartDay = 1
                WHERE [Key] = N'PTA' AND CycleRepeatsYearly = 0;
                """);

            // PTA's running school year, so today's roles have a cycle to move into.
            migrationBuilder.Sql("""
                DECLARE @now datetime2 = SYSUTCDATETIME();
                DECLARE @y int = CASE WHEN MONTH(@now) >= 7 THEN YEAR(@now) ELSE YEAR(@now) - 1 END;
                INSERT INTO OperationalCycles (Id, OrganizationTypeId, CycleTypeName, DisplayLabel, StartDate, EndDate, CreatedAtUtc)
                SELECT NEWID(), t.Id, N'School Year',
                       CONCAT(@y, N'-', @y + 1),
                       TODATETIMEOFFSET(DATETIMEFROMPARTS(@y, 7, 1, 0, 0, 0, 0), 0),
                       TODATETIMEOFFSET(DATETIMEFROMPARTS(@y + 1, 6, 30, 0, 0, 0, 0), 0),
                       SYSDATETIMEOFFSET()
                FROM OrganizationTypes t
                WHERE t.[Key] = N'PTA'
                  AND NOT EXISTS (SELECT 1 FROM OperationalCycles c
                                  WHERE c.OrganizationTypeId = t.Id
                                    AND c.StartDate <= SYSDATETIMEOFFSET() AND c.EndDate >= DATEADD(day, -1, SYSDATETIMEOFFSET()));
                """);

            // Today's roles go into their type's running cycle; a type with no
            // cycles leaves them ongoing (null), which always counts.
            migrationBuilder.Sql("""
                UPDATE r SET OperationalCycleId = (
                    SELECT TOP 1 c.Id FROM OperationalCycles c
                    WHERE c.OrganizationTypeId = o.OrganizationTypeId
                      AND c.StartDate <= SYSDATETIMEOFFSET() AND c.EndDate >= DATEADD(day, -1, SYSDATETIMEOFFSET())
                    ORDER BY c.StartDate DESC)
                FROM OrganizationRoles r
                JOIN Organizations o ON o.Id = r.OrganizationId;
                """);

            migrationBuilder.DropColumn(
                name: "SchoolYear",
                table: "OrganizationRoles");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_OrganizationRoles_OperationalCycles_OperationalCycleId",
                table: "OrganizationRoles");

            migrationBuilder.DropIndex(
                name: "IX_OrganizationRoles_OperationalCycleId",
                table: "OrganizationRoles");

            migrationBuilder.DropColumn(
                name: "IsOngoing",
                table: "TypeRoles");

            migrationBuilder.DropColumn(
                name: "CycleLabelStyle",
                table: "OrganizationTypes");

            migrationBuilder.DropColumn(
                name: "CycleName",
                table: "OrganizationTypes");

            migrationBuilder.DropColumn(
                name: "CycleRepeatsYearly",
                table: "OrganizationTypes");

            migrationBuilder.DropColumn(
                name: "CycleStartDay",
                table: "OrganizationTypes");

            migrationBuilder.DropColumn(
                name: "CycleStartMonth",
                table: "OrganizationTypes");

            migrationBuilder.DropColumn(
                name: "OperationalCycleId",
                table: "OrganizationRoles");

            migrationBuilder.DropColumn(
                name: "IsOngoing",
                table: "CustomRoles");

            migrationBuilder.AddColumn<string>(
                name: "SchoolYear",
                table: "OrganizationRoles",
                type: "nvarchar(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "");
        }
    }
}
