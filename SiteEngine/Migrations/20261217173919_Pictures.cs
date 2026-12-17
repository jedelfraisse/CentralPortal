using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SiteEngine.Migrations
{
    /// <inheritdoc />
    public partial class Pictures : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PictureFiles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Hash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Url = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Bytes = table.Column<long>(type: "bigint", nullable: false),
                    Width = table.Column<int>(type: "int", nullable: false),
                    Height = table.Column<int>(type: "int", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PictureFiles", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PictureLimits",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    MaxUploadBytes = table.Column<long>(type: "bigint", nullable: false),
                    MaxLongSidePixels = table.Column<int>(type: "int", nullable: false),
                    MaxTotalBytes = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PictureLimits", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PictureLimits_Organizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalTable: "Organizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Pictures",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PictureFileId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OwnerKind = table.Column<int>(type: "int", nullable: false),
                    OrganizationTypeId = table.Column<int>(type: "int", nullable: true),
                    OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    UploadedByIdentityUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Pictures", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Pictures_OrganizationTypes_OrganizationTypeId",
                        column: x => x.OrganizationTypeId,
                        principalTable: "OrganizationTypes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Pictures_Organizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalTable: "Organizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Pictures_PictureFiles_PictureFileId",
                        column: x => x.PictureFileId,
                        principalTable: "PictureFiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "PictureLimits",
                columns: new[] { "Id", "MaxLongSidePixels", "MaxTotalBytes", "MaxUploadBytes", "OrganizationId" },
                values: new object[] { new Guid("6d1f3c2a-9b7e-4c55-8a1e-2f4b6c8d0e11"), 2000, 209715200L, 10485760L, null });

            migrationBuilder.CreateIndex(
                name: "IX_PictureFiles_Hash",
                table: "PictureFiles",
                column: "Hash");

            migrationBuilder.CreateIndex(
                name: "IX_PictureFiles_Url",
                table: "PictureFiles",
                column: "Url",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PictureLimits_OrganizationId",
                table: "PictureLimits",
                column: "OrganizationId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Pictures_OrganizationId",
                table: "Pictures",
                column: "OrganizationId");

            migrationBuilder.CreateIndex(
                name: "IX_Pictures_OrganizationTypeId",
                table: "Pictures",
                column: "OrganizationTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_Pictures_OwnerKind_OrganizationTypeId_OrganizationId_PictureFileId",
                table: "Pictures",
                columns: new[] { "OwnerKind", "OrganizationTypeId", "OrganizationId", "PictureFileId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Pictures_PictureFileId",
                table: "Pictures",
                column: "PictureFileId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PictureLimits");

            migrationBuilder.DropTable(
                name: "Pictures");

            migrationBuilder.DropTable(
                name: "PictureFiles");
        }
    }
}
