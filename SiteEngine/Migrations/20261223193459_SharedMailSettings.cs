using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SiteEngine.Migrations
{
    /// <inheritdoc />
    public partial class SharedMailSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BounceReason",
                table: "SignInEmailAttempts",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "BouncedUtc",
                table: "SignInEmailAttempts",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MessageId",
                table: "SignInEmailAttempts",
                type: "nvarchar(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "MailSettings",
                columns: table => new
                {
                    Key = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Value = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    UpdatedUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MailSettings", x => x.Key);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SignInEmailAttempts_MessageId",
                table: "SignInEmailAttempts",
                column: "MessageId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MailSettings");

            migrationBuilder.DropIndex(
                name: "IX_SignInEmailAttempts_MessageId",
                table: "SignInEmailAttempts");

            migrationBuilder.DropColumn(
                name: "BounceReason",
                table: "SignInEmailAttempts");

            migrationBuilder.DropColumn(
                name: "BouncedUtc",
                table: "SignInEmailAttempts");

            migrationBuilder.DropColumn(
                name: "MessageId",
                table: "SignInEmailAttempts");
        }
    }
}
