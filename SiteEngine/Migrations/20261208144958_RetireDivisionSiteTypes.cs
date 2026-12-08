using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SiteEngine.Migrations
{
    /// <inheritdoc />
    public partial class RetireDivisionSiteTypes : Migration
    {
        // Only two kinds of website now: the Portal (0) and organization sites
        // (3) at any level (md/OrganizationSites.md, step 4).
        //  1. Stop if any website has no Organization: its parent link
        //     (ParentSiteId) is about to go, and the Organization is where
        //     that lives now.
        //  2. Copy a parent link only the site had onto its Organization.
        //  3. Division (1) and Local Unit (2) become Organization (3).
        //  4. Drop ParentSiteId, the unused ChildSites shadow column, the
        //     never-live HeaderLayoutStyle and the per-logo masthead sizing
        //     (every site now uses OrganizationLayout's one sizing rule).
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
IF EXISTS (SELECT 1 FROM Sites s WHERE s.SiteType <> 0 AND NOT EXISTS (SELECT 1 FROM Organizations o WHERE o.SiteId = s.Id))
    THROW 50000, 'RetireDivisionSiteTypes: some websites have no Organization. Link each one (Global Admin > Organizations) and run again.', 1;

UPDATE co SET co.ParentOrganizationId = po.Id, co.UpdatedAtUtc = SYSDATETIMEOFFSET()
FROM Sites s
JOIN Organizations co ON co.SiteId = s.Id
JOIN Organizations po ON po.SiteId = s.ParentSiteId
WHERE s.ParentSiteId IS NOT NULL AND co.ParentOrganizationId IS NULL AND po.Id <> co.Id;

UPDATE Sites SET SiteType = 3 WHERE SiteType IN (1, 2);
");

            migrationBuilder.DropForeignKey(
                name: "FK_Sites_Sites_ParentSiteId",
                table: "Sites");

            migrationBuilder.DropForeignKey(
                name: "FK_Sites_Sites_SiteId",
                table: "Sites");

            migrationBuilder.DropIndex(
                name: "IX_Sites_ParentSiteId",
                table: "Sites");

            migrationBuilder.DropIndex(
                name: "IX_Sites_SiteId",
                table: "Sites");

            migrationBuilder.DropIndex(
                name: "IX_Sites_SiteType_ParentSiteId_SiteName",
                table: "Sites");

            migrationBuilder.DropColumn(
                name: "DistrictLogoHeight",
                table: "Sites");

            migrationBuilder.DropColumn(
                name: "DistrictLogoPreserveAspectRatio",
                table: "Sites");

            migrationBuilder.DropColumn(
                name: "DistrictLogoWidth",
                table: "Sites");

            migrationBuilder.DropColumn(
                name: "GeneratedLogoHeight",
                table: "Sites");

            migrationBuilder.DropColumn(
                name: "GeneratedLogoPreserveAspectRatio",
                table: "Sites");

            migrationBuilder.DropColumn(
                name: "GeneratedLogoWidth",
                table: "Sites");

            migrationBuilder.DropColumn(
                name: "HeaderLayoutStyle",
                table: "Sites");

            migrationBuilder.DropColumn(
                name: "MastheadLogoDefaultHeight",
                table: "Sites");

            migrationBuilder.DropColumn(
                name: "MastheadLogoDefaultWidth",
                table: "Sites");

            migrationBuilder.DropColumn(
                name: "ParentSiteId",
                table: "Sites");

            migrationBuilder.DropColumn(
                name: "PartnerLogoHeight",
                table: "Sites");

            migrationBuilder.DropColumn(
                name: "PartnerLogoPreserveAspectRatio",
                table: "Sites");

            migrationBuilder.DropColumn(
                name: "PartnerLogoWidth",
                table: "Sites");

            migrationBuilder.DropColumn(
                name: "PtaVariantLogoHeight",
                table: "Sites");

            migrationBuilder.DropColumn(
                name: "PtaVariantLogoPreserveAspectRatio",
                table: "Sites");

            migrationBuilder.DropColumn(
                name: "PtaVariantLogoWidth",
                table: "Sites");

            migrationBuilder.DropColumn(
                name: "SiteId",
                table: "Sites");

            migrationBuilder.CreateIndex(
                name: "IX_Sites_SiteType_SiteName",
                table: "Sites",
                columns: new[] { "SiteType", "SiteName" });
        }

        /// <inheritdoc />
        // Not reversible: Division and Local Unit can't be told apart again,
        // and the dropped sizing values are gone. Restore from backup.
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new NotSupportedException("RetireDivisionSiteTypes can't be undone; restore the database from the backup taken before deploying.");
        }
    }
}
