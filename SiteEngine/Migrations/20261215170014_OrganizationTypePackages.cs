using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SiteEngine.Migrations
{
    /// <summary>
    /// Organization Types become packages like tools (md/OrganizationTypes.md):
    /// a stable Key to match them across dev, stage and live, a status from
    /// ReleaseStatus, and a shown/hidden switch. Every existing type keeps
    /// showing, as Available. Databases that already have types also get the
    /// two hidden starter types (SeedData adds them on a fresh database).
    /// </summary>
    public partial class OrganizationTypePackages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsVisible",
                table: "OrganizationTypes",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "Key",
                table: "OrganizationTypes",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Status",
                table: "OrganizationTypes",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "Available");

            // Keys from names. The two SeedData knows get their exact keys; any
            // other drops spaces and punctuation, the same on every database,
            // so dev, stage and live end up matching.
            migrationBuilder.Sql("UPDATE OrganizationTypes SET [Key] = 'PTA' WHERE Name = 'PTA';");
            migrationBuilder.Sql("UPDATE OrganizationTypes SET [Key] = 'CommunityGroup' WHERE Name = 'Community group';");
            migrationBuilder.Sql(@"
UPDATE OrganizationTypes
SET [Key] = REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(
    Name, ' ', ''), '-', ''), '&', ''), '.', ''), ',', ''), '''', ''), '/', ''), '(', ''), ')', ''), '_', '')
WHERE [Key] = '';");
            // Anything still empty or taken gets its Id added.
            migrationBuilder.Sql(@"
UPDATE t SET [Key] = t.[Key] + 'Type' + CAST(t.Id AS nvarchar(20))
FROM OrganizationTypes t
WHERE t.[Key] = ''
   OR EXISTS (SELECT 1 FROM OrganizationTypes o WHERE o.[Key] = t.[Key] AND o.Id < t.Id);");

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationTypes_Key",
                table: "OrganizationTypes",
                column: "Key",
                unique: true);

            // Hidden starter types (md/LaunchFocus.md, "Workplace groups, unions
            // and buying groups"). Text kept in step with SeedData.
            migrationBuilder.Sql(@"
IF EXISTS (SELECT 1 FROM OrganizationTypes) AND NOT EXISTS (SELECT 1 FROM OrganizationTypes WHERE [Key] = 'LaborUnion' OR Name = 'Labor union')
BEGIN
    INSERT OrganizationTypes ([Key], Name, Description, IconClass, SortOrder, IdentifierRequirement, MemberIdentifierRequirement, Status, IsVisible)
    VALUES ('LaborUnion', 'Labor union',
        'Labor unions run by their members: a local, the council above it and the national or international union. Officers change, and elections, meetings, dues and yearly filings come round every year.',
        'fa-solid fa-helmet-safety', 50, 0, 0, 'Concept', 0);
    DECLARE @union int = SCOPE_IDENTITY();
    INSERT OrganizationLevels (Id, OrganizationTypeId, Name, Rank, IsSiteEligible, CreatedAtUtc, UpdatedAtUtc) VALUES
        (NEWID(), @union, 'International union', 1, 1, SYSUTCDATETIME(), SYSUTCDATETIME()),
        (NEWID(), @union, 'Council', 2, 1, SYSUTCDATETIME(), SYSUTCDATETIME()),
        (NEWID(), @union, 'Local', 3, 1, SYSUTCDATETIME(), SYSUTCDATETIME());
END");
            migrationBuilder.Sql(@"
IF EXISTS (SELECT 1 FROM OrganizationTypes) AND NOT EXISTS (SELECT 1 FROM OrganizationTypes WHERE [Key] = 'WorkplaceGroup' OR Name = 'Workplace group')
BEGIN
    INSERT OrganizationTypes ([Key], Name, Description, IconClass, SortOrder, IdentifierRequirement, MemberIdentifierRequirement, Status, IsVisible)
    VALUES ('WorkplaceGroup', 'Workplace group',
        'Volunteer groups inside a workplace: a social committee, a giving campaign, an employee resource group or a club. Leaders change every year or two; what they know stays with the group.',
        'fa-solid fa-briefcase', 60, 0, 0, 'Concept', 0);
    DECLARE @workplace int = SCOPE_IDENTITY();
    INSERT OrganizationLevels (Id, OrganizationTypeId, Name, Rank, IsSiteEligible, CreatedAtUtc, UpdatedAtUtc) VALUES
        (NEWID(), @workplace, 'Group', 1, 1, SYSUTCDATETIME(), SYSUTCDATETIME());
END");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_OrganizationTypes_Key",
                table: "OrganizationTypes");

            migrationBuilder.DropColumn(
                name: "IsVisible",
                table: "OrganizationTypes");

            migrationBuilder.DropColumn(
                name: "Key",
                table: "OrganizationTypes");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "OrganizationTypes");
        }
    }
}
