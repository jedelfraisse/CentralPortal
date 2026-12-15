using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SiteEngine.Migrations
{
    /// <summary>
    /// Tool statuses become a fixed list (SiteEngine/Tools/ToolStatus.cs) and
    /// the Highlight flag gives way to IsCore (part of Central Portal itself,
    /// e.g. Website). Not a rename: a highlighted tool isn't a core one.
    /// </summary>
    public partial class ToolListingStatuses : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Highlight",
                table: "ToolListings");

            migrationBuilder.AddColumn<bool>(
                name: "IsCore",
                table: "ToolListings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            // Old free-text statuses onto the fixed list.
            migrationBuilder.Sql("UPDATE ToolListings SET Status = 'Planning' WHERE Status = 'Arriving first';");
            migrationBuilder.Sql("UPDATE ToolListings SET Status = 'Preview' WHERE Status = 'Beta';");
            migrationBuilder.Sql("UPDATE ToolListings SET Status = 'Available' WHERE Status = 'Ready';");
            migrationBuilder.Sql("UPDATE ToolListings SET Status = 'Concept' WHERE Status NOT IN ('Concept', 'Planning', 'In development', 'Preview', 'Available', 'Retired');");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsCore",
                table: "ToolListings");

            migrationBuilder.AddColumn<bool>(
                name: "Highlight",
                table: "ToolListings",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }
    }
}
