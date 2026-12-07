using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SiteEngine.Migrations
{
    /// <inheritdoc />
    public partial class AddSearchEngineVisibility : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "ShowInSearchEngines",
                table: "Sites",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "HideFromSearchEngines",
                table: "PortalConfig",
                type: "bit",
                nullable: false,
                defaultValue: false);

            // The Portal stays listed; every Division/Local Unit site starts
            // hidden until it launches (SiteType.Portal = 0).
            migrationBuilder.Sql("UPDATE Sites SET ShowInSearchEngines = 1 WHERE SiteType = 0;");

            // The stage copy (centralportal.delfraisse.com) is hidden as a whole.
            // Harmless anywhere else: no other installation's domain matches.
            migrationBuilder.Sql("UPDATE PortalConfig SET HideFromSearchEngines = 1 WHERE PortalDomain LIKE '%delfraisse.com';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ShowInSearchEngines",
                table: "Sites");

            migrationBuilder.DropColumn(
                name: "HideFromSearchEngines",
                table: "PortalConfig");
        }
    }
}
