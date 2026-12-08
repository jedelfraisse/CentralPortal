using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SiteEngine.Migrations
{
    /// <inheritdoc />
    public partial class AddSiteNotice : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "NoticeMode",
                table: "Sites",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "NoticeText",
                table: "Sites",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ShowSiteNotice",
                table: "PortalConfig",
                type: "bit",
                nullable: false,
                // Existing installations start with the notice on, like new ones.
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "SiteNoticeText",
                table: "PortalConfig",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: false,
                defaultValue: "Central Portal is in early development. Anything entered here may be reset, so please don't add real member information yet.");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "NoticeMode",
                table: "Sites");

            migrationBuilder.DropColumn(
                name: "NoticeText",
                table: "Sites");

            migrationBuilder.DropColumn(
                name: "ShowSiteNotice",
                table: "PortalConfig");

            migrationBuilder.DropColumn(
                name: "SiteNoticeText",
                table: "PortalConfig");
        }
    }
}
