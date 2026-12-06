using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SiteEngine.Migrations
{
    /// <inheritdoc />
    public partial class AddTerminology : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "MemberIdentifierLabel",
                table: "OrganizationTypes",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MemberIdentifierRequirement",
                table: "OrganizationTypes",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "IdentifierLabel",
                table: "OrganizationLevels",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PluralName",
                table: "OrganizationLevels",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MemberIdentifierLabel",
                table: "OrganizationTypes");

            migrationBuilder.DropColumn(
                name: "MemberIdentifierRequirement",
                table: "OrganizationTypes");

            migrationBuilder.DropColumn(
                name: "IdentifierLabel",
                table: "OrganizationLevels");

            migrationBuilder.DropColumn(
                name: "PluralName",
                table: "OrganizationLevels");
        }
    }
}
