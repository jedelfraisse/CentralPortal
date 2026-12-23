using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SiteEngine.Migrations
{
    /// <inheritdoc />
    public partial class TypeWebsiteStarter : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DefaultLayout",
                table: "OrganizationTypes",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "LogoRule",
                table: "OrganizationTypes",
                type: "int",
                nullable: false,
                defaultValue: 0);

            // The generated logo was tied to the type keyed "PTA"; it keeps it.
            migrationBuilder.Sql("UPDATE OrganizationTypes SET LogoRule = 1 WHERE [Key] = 'PTA'");

            migrationBuilder.CreateTable(
                name: "TypeSiteSections",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrganizationTypeId = table.Column<int>(type: "int", nullable: false),
                    Key = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Kind = table.Column<int>(type: "int", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Slug = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Intro = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TypeSiteSections", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TypeSiteSections_OrganizationTypes_OrganizationTypeId",
                        column: x => x.OrganizationTypeId,
                        principalTable: "OrganizationTypes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TypeSiteSections_OrganizationTypeId_Key",
                table: "TypeSiteSections",
                columns: new[] { "OrganizationTypeId", "Key" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TypeSiteSections");

            migrationBuilder.DropColumn(
                name: "DefaultLayout",
                table: "OrganizationTypes");

            migrationBuilder.DropColumn(
                name: "LogoRule",
                table: "OrganizationTypes");
        }
    }
}
