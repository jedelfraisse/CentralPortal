using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SiteEngine.Migrations
{
    /// <inheritdoc />
    public partial class MoveRolesToOrganizations : Migration
    {
        /// <inheritdoc />
        // Roles move from Site to Organization (md/OrganizationSites.md, step 3).
        // Runs before SeedData at startup, so it moves the data itself:
        //  1. Stop if any role, custom role or board position is on a website
        //     with no Organization (there should be none: every site has had
        //     one since the Phase 1 backfill). Nothing is lost silently.
        //  2. Roles on the Portal become PlatformRoles (Global Admin = 5,
        //     Portal admin = 3); other Portal roles meant nothing and go.
        //  3. The DivisionAdmin cascade becomes explicit: an Administrative
        //     ParentAccessGrant from each Division's Organization to each of
        //     its Local Units' Organizations, where someone held DivisionAdmin
        //     (or higher) on the Division.
        //  4. Every other role becomes an OrganizationRole in its site's
        //     Organization (same Id). DivisionAdmin (4) and a SuperAdmin held
        //     on a group's own site become SiteAdmin (3) there.
        //  5. CustomRoles and BoardPositions are re-pointed the same way.
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            const string portal = "'0F89AC2B-A0AC-40B8-B886-FD117E35903C'";

            migrationBuilder.Sql($@"
IF EXISTS (SELECT 1 FROM SiteUserRoles r WHERE r.SiteId <> {portal} AND NOT EXISTS (SELECT 1 FROM Organizations o WHERE o.SiteId = r.SiteId))
   OR EXISTS (SELECT 1 FROM CustomRoles c WHERE c.SiteId <> {portal} AND NOT EXISTS (SELECT 1 FROM Organizations o WHERE o.SiteId = c.SiteId))
   OR EXISTS (SELECT 1 FROM BoardPositions b WHERE b.SiteId <> {portal} AND NOT EXISTS (SELECT 1 FROM Organizations o WHERE o.SiteId = b.SiteId))
    THROW 50000, 'MoveRolesToOrganizations: some roles are on a website with no Organization. Link each site to an Organization (Global Admin > Organizations) and run again.', 1;
");

            migrationBuilder.DropForeignKey(
                name: "FK_BoardPositions_Sites_SiteId",
                table: "BoardPositions");

            migrationBuilder.DropForeignKey(
                name: "FK_CustomRoles_Sites_SiteId",
                table: "CustomRoles");

            migrationBuilder.CreateTable(
                name: "PlatformRoles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SiteUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Role = table.Column<int>(type: "int", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlatformRoles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PlatformRoles_SiteUsers_SiteUserId",
                        column: x => x.SiteUserId,
                        principalTable: "SiteUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "OrganizationRoles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SiteUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Role = table.Column<int>(type: "int", nullable: true),
                    CustomRoleId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SchoolYear = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    StartUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    EndUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    IsPrimaryContact = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrganizationRoles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OrganizationRoles_CustomRoles_CustomRoleId",
                        column: x => x.CustomRoleId,
                        principalTable: "CustomRoles",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_OrganizationRoles_Organizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalTable: "Organizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_OrganizationRoles_SiteUsers_SiteUserId",
                        column: x => x.SiteUserId,
                        principalTable: "SiteUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.Sql($@"
INSERT INTO PlatformRoles (Id, SiteUserId, Role, CreatedAtUtc)
SELECT NEWID(), SiteUserId, MappedRole, MIN(COALESCE(StartUtc, SYSDATETIMEOFFSET()))
FROM (SELECT SiteUserId, StartUtc, CASE WHEN Role = 4 THEN 3 ELSE Role END AS MappedRole
      FROM SiteUserRoles WHERE SiteId = {portal}) r
WHERE MappedRole IN (3, 5)
GROUP BY SiteUserId, MappedRole;
");

            migrationBuilder.Sql($@"
WITH Pairs AS (
    SELECT DISTINCT po.Id AS ParentOrganizationId, co.Id AS ChildOrganizationId
    FROM SiteUserRoles r
    JOIN Sites child ON child.ParentSiteId = r.SiteId
    JOIN Organizations po ON po.SiteId = r.SiteId
    JOIN Organizations co ON co.SiteId = child.Id
    WHERE r.SiteId <> {portal} AND r.Role >= 4
)
MERGE ParentAccessGrants AS g
USING Pairs AS p
   ON g.ParentOrganizationId = p.ParentOrganizationId AND g.ChildOrganizationId = p.ChildOrganizationId
WHEN MATCHED THEN UPDATE SET AccessLevel = 2, UpdatedAtUtc = SYSDATETIMEOFFSET()
WHEN NOT MATCHED THEN INSERT (Id, ParentOrganizationId, ChildOrganizationId, AccessLevel, CreatedAtUtc, UpdatedAtUtc)
    VALUES (NEWID(), p.ParentOrganizationId, p.ChildOrganizationId, 2, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET());
");

            // Custom roles first: OrganizationRoles reference them.
            migrationBuilder.Sql($@"
UPDATE c SET c.SiteId = o.Id FROM CustomRoles c JOIN Organizations o ON o.SiteId = c.SiteId;
UPDATE b SET b.SiteId = o.Id FROM BoardPositions b JOIN Organizations o ON o.SiteId = b.SiteId;
DELETE FROM BoardPositions WHERE SiteId = {portal};

INSERT INTO OrganizationRoles (Id, OrganizationId, SiteUserId, Role, CustomRoleId, SchoolYear, StartUtc, EndUtc, IsPrimaryContact)
SELECT r.Id, o.Id, r.SiteUserId,
       CASE WHEN r.Role IN (4, 5) THEN 3 ELSE r.Role END,
       CASE WHEN r.CustomRoleId IS NOT NULL AND EXISTS (SELECT 1 FROM CustomRoles c WHERE c.Id = r.CustomRoleId AND c.SiteId <> {portal}) THEN r.CustomRoleId END,
       r.SchoolYear, r.StartUtc, r.EndUtc, r.IsPrimaryContact
FROM SiteUserRoles r
JOIN Organizations o ON o.SiteId = r.SiteId
WHERE r.SiteId <> {portal};
");

            migrationBuilder.DropTable(
                name: "SiteUserRoles");

            migrationBuilder.Sql($"DELETE FROM CustomRoles WHERE SiteId = {portal};");

            migrationBuilder.RenameColumn(
                name: "SiteId",
                table: "CustomRoles",
                newName: "OrganizationId");

            migrationBuilder.RenameIndex(
                name: "IX_CustomRoles_SiteId",
                table: "CustomRoles",
                newName: "IX_CustomRoles_OrganizationId");

            migrationBuilder.RenameColumn(
                name: "SiteId",
                table: "BoardPositions",
                newName: "OrganizationId");

            migrationBuilder.RenameIndex(
                name: "IX_BoardPositions_SiteId",
                table: "BoardPositions",
                newName: "IX_BoardPositions_OrganizationId");

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationRoles_CustomRoleId",
                table: "OrganizationRoles",
                column: "CustomRoleId");

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationRoles_OrganizationId",
                table: "OrganizationRoles",
                column: "OrganizationId");

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationRoles_SiteUserId",
                table: "OrganizationRoles",
                column: "SiteUserId");

            migrationBuilder.CreateIndex(
                name: "IX_PlatformRoles_SiteUserId_Role",
                table: "PlatformRoles",
                columns: new[] { "SiteUserId", "Role" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_BoardPositions_Organizations_OrganizationId",
                table: "BoardPositions",
                column: "OrganizationId",
                principalTable: "Organizations",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_CustomRoles_Organizations_OrganizationId",
                table: "CustomRoles",
                column: "OrganizationId",
                principalTable: "Organizations",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        // Not reversible: roles have been re-keyed and merged (DivisionAdmin
        // became grants). Restore from the backup taken before deploying.
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new NotSupportedException("MoveRolesToOrganizations can't be undone; restore the database from the backup taken before deploying.");
        }
    }
}
