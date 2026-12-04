using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Materials.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ContentVersionChecklistItems : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "cvchk_content_version_checklist_item",
                schema: "materials",
                columns: table => new
                {
                    cvchk_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    cvchk_block_id = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    cvchk_item_id = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    covex_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cvchk_content_version_checklist_item", x => x.cvchk_id);
                    table.ForeignKey(
                        name: "FK_cvchk_covex_id",
                        column: x => x.covex_id,
                        principalSchema: "materials",
                        principalTable: "covex_content_version",
                        principalColumn: "covex_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_cvchk_covex_id",
                schema: "materials",
                table: "cvchk_content_version_checklist_item",
                column: "covex_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "cvchk_content_version_checklist_item",
                schema: "materials");
        }
    }
}
