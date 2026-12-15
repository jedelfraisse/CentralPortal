using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SiteEngine.Migrations
{
    /// <inheritdoc />
    public partial class PersonSplit : Migration
    {
        // SiteUsers becomes People, renamed in place so every account keeps its
        // profile and roles (CLAUDE.md §0c). The login link becomes optional, a
        // record without one belongs to the group that added it, and emails
        // are stored lower case for "one Person per email" (PersonLookup).
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(name: "FK_BoardPositions_SiteUsers_SiteUserId", table: "BoardPositions");
            migrationBuilder.DropForeignKey(name: "FK_OrganizationRoles_SiteUsers_SiteUserId", table: "OrganizationRoles");
            migrationBuilder.DropForeignKey(name: "FK_PlatformRoles_SiteUsers_SiteUserId", table: "PlatformRoles");
            migrationBuilder.DropForeignKey(name: "FK_SiteUsers_AspNetUsers_IdentityUserId", table: "SiteUsers");
            migrationBuilder.DropIndex(name: "IX_SiteUsers_IdentityUserId", table: "SiteUsers");
            migrationBuilder.DropPrimaryKey(name: "PK_SiteUsers", table: "SiteUsers");

            migrationBuilder.RenameTable(name: "SiteUsers", newName: "People");
            migrationBuilder.RenameColumn(name: "PreferredEmail", table: "People", newName: "Email");

            migrationBuilder.AlterColumn<string>(
                name: "IdentityUserId",
                table: "People",
                type: "nvarchar(450)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(450)");

            migrationBuilder.AddColumn<Guid>(
                name: "AddedByOrganizationId",
                table: "People",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddPrimaryKey(name: "PK_People", table: "People", column: "Id");

            migrationBuilder.Sql("UPDATE People SET Email = LOWER(LTRIM(RTRIM(Email))) WHERE Email IS NOT NULL;");

            migrationBuilder.RenameColumn(name: "SiteUserId", table: "PlatformRoles", newName: "PersonId");
            migrationBuilder.RenameIndex(name: "IX_PlatformRoles_SiteUserId_Role", table: "PlatformRoles", newName: "IX_PlatformRoles_PersonId_Role");
            migrationBuilder.RenameColumn(name: "SiteUserId", table: "OrganizationRoles", newName: "PersonId");
            migrationBuilder.RenameIndex(name: "IX_OrganizationRoles_SiteUserId", table: "OrganizationRoles", newName: "IX_OrganizationRoles_PersonId");
            migrationBuilder.RenameColumn(name: "SiteUserId", table: "BoardPositions", newName: "PersonId");
            migrationBuilder.RenameIndex(name: "IX_BoardPositions_SiteUserId", table: "BoardPositions", newName: "IX_BoardPositions_PersonId");

            migrationBuilder.CreateIndex(
                name: "IX_People_AddedByOrganizationId",
                table: "People",
                column: "AddedByOrganizationId");

            migrationBuilder.CreateIndex(
                name: "IX_People_Email",
                table: "People",
                column: "Email",
                unique: true,
                filter: "[Email] IS NOT NULL AND [IdentityUserId] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_People_IdentityUserId",
                table: "People",
                column: "IdentityUserId",
                unique: true,
                filter: "[IdentityUserId] IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_People_AspNetUsers_IdentityUserId",
                table: "People",
                column: "IdentityUserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_People_Organizations_AddedByOrganizationId",
                table: "People",
                column: "AddedByOrganizationId",
                principalTable: "Organizations",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_BoardPositions_People_PersonId",
                table: "BoardPositions",
                column: "PersonId",
                principalTable: "People",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_OrganizationRoles_People_PersonId",
                table: "OrganizationRoles",
                column: "PersonId",
                principalTable: "People",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_PlatformRoles_People_PersonId",
                table: "PlatformRoles",
                column: "PersonId",
                principalTable: "People",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        // Back to SiteUsers. Records with no account can't exist there, so they
        // (and their roles) are deleted first.
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(name: "FK_BoardPositions_People_PersonId", table: "BoardPositions");
            migrationBuilder.DropForeignKey(name: "FK_OrganizationRoles_People_PersonId", table: "OrganizationRoles");
            migrationBuilder.DropForeignKey(name: "FK_PlatformRoles_People_PersonId", table: "PlatformRoles");
            migrationBuilder.DropForeignKey(name: "FK_People_AspNetUsers_IdentityUserId", table: "People");
            migrationBuilder.DropForeignKey(name: "FK_People_Organizations_AddedByOrganizationId", table: "People");
            migrationBuilder.DropIndex(name: "IX_People_AddedByOrganizationId", table: "People");
            migrationBuilder.DropIndex(name: "IX_People_Email", table: "People");
            migrationBuilder.DropIndex(name: "IX_People_IdentityUserId", table: "People");

            migrationBuilder.Sql("""
                DELETE FROM OrganizationRoles WHERE PersonId IN (SELECT Id FROM People WHERE IdentityUserId IS NULL);
                DELETE FROM BoardPositions WHERE PersonId IN (SELECT Id FROM People WHERE IdentityUserId IS NULL);
                DELETE FROM PlatformRoles WHERE PersonId IN (SELECT Id FROM People WHERE IdentityUserId IS NULL);
                DELETE FROM People WHERE IdentityUserId IS NULL;
                """);

            migrationBuilder.RenameColumn(name: "PersonId", table: "PlatformRoles", newName: "SiteUserId");
            migrationBuilder.RenameIndex(name: "IX_PlatformRoles_PersonId_Role", table: "PlatformRoles", newName: "IX_PlatformRoles_SiteUserId_Role");
            migrationBuilder.RenameColumn(name: "PersonId", table: "OrganizationRoles", newName: "SiteUserId");
            migrationBuilder.RenameIndex(name: "IX_OrganizationRoles_PersonId", table: "OrganizationRoles", newName: "IX_OrganizationRoles_SiteUserId");
            migrationBuilder.RenameColumn(name: "PersonId", table: "BoardPositions", newName: "SiteUserId");
            migrationBuilder.RenameIndex(name: "IX_BoardPositions_PersonId", table: "BoardPositions", newName: "IX_BoardPositions_SiteUserId");

            migrationBuilder.DropPrimaryKey(name: "PK_People", table: "People");
            migrationBuilder.DropColumn(name: "AddedByOrganizationId", table: "People");
            migrationBuilder.AlterColumn<string>(
                name: "IdentityUserId",
                table: "People",
                type: "nvarchar(450)",
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(450)",
                oldNullable: true);
            migrationBuilder.RenameColumn(name: "Email", table: "People", newName: "PreferredEmail");
            migrationBuilder.RenameTable(name: "People", newName: "SiteUsers");
            migrationBuilder.AddPrimaryKey(name: "PK_SiteUsers", table: "SiteUsers", column: "Id");
            migrationBuilder.CreateIndex(name: "IX_SiteUsers_IdentityUserId", table: "SiteUsers", column: "IdentityUserId");

            migrationBuilder.AddForeignKey(name: "FK_SiteUsers_AspNetUsers_IdentityUserId", table: "SiteUsers", column: "IdentityUserId",
                principalTable: "AspNetUsers", principalColumn: "Id", onDelete: ReferentialAction.Cascade);
            migrationBuilder.AddForeignKey(name: "FK_BoardPositions_SiteUsers_SiteUserId", table: "BoardPositions", column: "SiteUserId",
                principalTable: "SiteUsers", principalColumn: "Id", onDelete: ReferentialAction.Cascade);
            migrationBuilder.AddForeignKey(name: "FK_OrganizationRoles_SiteUsers_SiteUserId", table: "OrganizationRoles", column: "SiteUserId",
                principalTable: "SiteUsers", principalColumn: "Id", onDelete: ReferentialAction.Cascade);
            migrationBuilder.AddForeignKey(name: "FK_PlatformRoles_SiteUsers_SiteUserId", table: "PlatformRoles", column: "SiteUserId",
                principalTable: "SiteUsers", principalColumn: "Id", onDelete: ReferentialAction.Cascade);
        }
    }
}
