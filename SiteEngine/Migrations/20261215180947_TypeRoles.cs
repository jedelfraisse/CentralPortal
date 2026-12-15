using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SiteEngine.Migrations
{
    /// <inheritdoc />
    public partial class TypeRoles : Migration
    {
        // Type key, role key, name, description, level (1 Member, 2 Officer,
        // 3 Admin), extra actions, order.
        private static readonly (string, string, string, string, int, string, int)[] PremadeRoles =
        [
            ("PTA", "President", "President", "Leads the board and the group. Can run everything on the site.", 3, "", 1),
            ("PTA", "VicePresident", "Vice President", "Stands in for the President and often runs events.", 2, "EventHub.Manage", 2),
            ("PTA", "Secretary", "Secretary", "Keeps minutes and records.", 2, "", 3),
            ("PTA", "Treasurer", "Treasurer", "Looks after the money: budget, deposits and reports.", 2, "", 4),
            ("PTA", "CommitteeChair", "Committee Chair", "Leads one committee or event.", 1, "EventHub.View", 5),
            ("LaborUnion", "President", "President", "Leads the local and its executive board.", 3, "", 1),
            ("LaborUnion", "SecretaryTreasurer", "Secretary-Treasurer", "Keeps records and the local's money.", 2, "", 2),
            ("LaborUnion", "Steward", "Steward", "Represents members at work.", 1, "", 3),
        ];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_CustomRoles_OrganizationId",
                table: "CustomRoles");

            migrationBuilder.DropColumn(
                name: "SchoolYear",
                table: "CustomRoles");

            migrationBuilder.AddColumn<Guid>(
                name: "TypeRoleId",
                table: "OrganizationRoles",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AccessLevel",
                table: "CustomRoles",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<string>(
                name: "Actions",
                table: "CustomRoles",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "CopiedAccessLevel",
                table: "CustomRoles",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CopiedActions",
                table: "CustomRoles",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CopiedFromTypeRoleId",
                table: "CustomRoles",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CreatedAtUtc",
                table: "CustomRoles",
                type: "datetimeoffset",
                nullable: false,
                defaultValueSql: "SYSUTCDATETIME()");

            migrationBuilder.AddColumn<string>(
                name: "Description",
                table: "CustomRoles",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "TypeRoles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrganizationTypeId = table.Column<int>(type: "int", nullable: false),
                    Key = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    AccessLevel = table.Column<int>(type: "int", nullable: false),
                    Actions = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TypeRoles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TypeRoles_OrganizationTypes_OrganizationTypeId",
                        column: x => x.OrganizationTypeId,
                        principalTable: "OrganizationTypes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationRoles_TypeRoleId",
                table: "OrganizationRoles",
                column: "TypeRoleId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomRoles_CopiedFromTypeRoleId",
                table: "CustomRoles",
                column: "CopiedFromTypeRoleId");

            // A group's role names become unique: number any repeats first.
            migrationBuilder.Sql(@"
WITH d AS (SELECT Name, ROW_NUMBER() OVER (PARTITION BY OrganizationId, Name ORDER BY Id) AS n FROM CustomRoles)
UPDATE d SET Name = LEFT(Name, 120) + N' (' + CAST(n AS nvarchar(6)) + N')' WHERE n > 1;");

            migrationBuilder.CreateIndex(
                name: "IX_CustomRoles_OrganizationId_Name",
                table: "CustomRoles",
                columns: new[] { "OrganizationId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TypeRoles_OrganizationTypeId_Key",
                table: "TypeRoles",
                columns: new[] { "OrganizationTypeId", "Key" },
                unique: true);

            // Premade roles for the types already here, by type Key. A fresh
            // install gets the same from SeedData; keep the two in step.
            foreach (var (typeKey, key, name, description, level, actions, order) in PremadeRoles)
                migrationBuilder.Sql($@"
INSERT INTO TypeRoles (Id, OrganizationTypeId, [Key], Name, Description, AccessLevel, Actions, SortOrder, UpdatedAtUtc)
SELECT NEWID(), t.Id, N'{key}', N'{name}', N'{description.Replace("'", "''")}', {level}, N'{actions}', {order}, SYSUTCDATETIME()
FROM OrganizationTypes t
WHERE t.[Key] = N'{typeKey}'
  AND NOT EXISTS (SELECT 1 FROM TypeRoles r WHERE r.OrganizationTypeId = t.Id AND r.[Key] = N'{key}');");

            migrationBuilder.AddForeignKey(
                name: "FK_CustomRoles_TypeRoles_CopiedFromTypeRoleId",
                table: "CustomRoles",
                column: "CopiedFromTypeRoleId",
                principalTable: "TypeRoles",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_OrganizationRoles_TypeRoles_TypeRoleId",
                table: "OrganizationRoles",
                column: "TypeRoleId",
                principalTable: "TypeRoles",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CustomRoles_TypeRoles_CopiedFromTypeRoleId",
                table: "CustomRoles");

            migrationBuilder.DropForeignKey(
                name: "FK_OrganizationRoles_TypeRoles_TypeRoleId",
                table: "OrganizationRoles");

            migrationBuilder.DropTable(
                name: "TypeRoles");

            migrationBuilder.DropIndex(
                name: "IX_OrganizationRoles_TypeRoleId",
                table: "OrganizationRoles");

            migrationBuilder.DropIndex(
                name: "IX_CustomRoles_CopiedFromTypeRoleId",
                table: "CustomRoles");

            migrationBuilder.DropIndex(
                name: "IX_CustomRoles_OrganizationId_Name",
                table: "CustomRoles");

            migrationBuilder.DropColumn(
                name: "TypeRoleId",
                table: "OrganizationRoles");

            migrationBuilder.DropColumn(
                name: "AccessLevel",
                table: "CustomRoles");

            migrationBuilder.DropColumn(
                name: "Actions",
                table: "CustomRoles");

            migrationBuilder.DropColumn(
                name: "CopiedAccessLevel",
                table: "CustomRoles");

            migrationBuilder.DropColumn(
                name: "CopiedActions",
                table: "CustomRoles");

            migrationBuilder.DropColumn(
                name: "CopiedFromTypeRoleId",
                table: "CustomRoles");

            migrationBuilder.DropColumn(
                name: "CreatedAtUtc",
                table: "CustomRoles");

            migrationBuilder.DropColumn(
                name: "Description",
                table: "CustomRoles");

            migrationBuilder.AddColumn<string>(
                name: "SchoolYear",
                table: "CustomRoles",
                type: "nvarchar(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "IX_CustomRoles_OrganizationId",
                table: "CustomRoles",
                column: "OrganizationId");
        }
    }
}
