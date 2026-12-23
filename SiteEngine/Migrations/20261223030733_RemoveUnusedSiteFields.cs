using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SiteEngine.Migrations
{
    /// <inheritdoc />
    public partial class RemoveUnusedSiteFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "HeaderText",
                table: "Sites");

            migrationBuilder.DropColumn(
                name: "MenuBackgroundImageUrl",
                table: "Sites");

            migrationBuilder.DropColumn(
                name: "PageBackgroundImageUrl",
                table: "Sites");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "HeaderText",
                table: "Sites",
                type: "nvarchar(1024)",
                maxLength: 1024,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "MenuBackgroundImageUrl",
                table: "Sites",
                type: "nvarchar(512)",
                maxLength: 512,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PageBackgroundImageUrl",
                table: "Sites",
                type: "nvarchar(512)",
                maxLength: 512,
                nullable: true);
        }
    }
}
