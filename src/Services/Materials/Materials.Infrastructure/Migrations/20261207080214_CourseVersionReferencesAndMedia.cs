using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Materials.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class CourseVersionReferencesAndMedia : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "cumed_course_version_media",
                schema: "materials",
                columns: table => new
                {
                    cumed_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    cumed_media_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    cuvex_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cumed_course_version_media", x => x.cumed_id);
                    table.ForeignKey(
                        name: "FK_cumed_cuvex_id",
                        column: x => x.cuvex_id,
                        principalSchema: "materials",
                        principalTable: "cuvex_course_version",
                        principalColumn: "cuvex_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "curef_course_version_reference",
                schema: "materials",
                columns: table => new
                {
                    curef_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    curef_kind = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    curef_external_id = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    curef_code = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    cuvex_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_curef_course_version_reference", x => x.curef_id);
                    table.CheckConstraint("CK_curef_curef_external_id_xor_code", "([curef_external_id] IS NULL AND [curef_code] IS NOT NULL) OR ([curef_external_id] IS NOT NULL AND [curef_code] IS NULL)");
                    table.CheckConstraint("CK_curef_curef_kind", "[curef_kind] IN ('quiz', 'exercise', 'test', 'tool', 'content', 'term')");
                    table.ForeignKey(
                        name: "FK_curef_cuvex_id",
                        column: x => x.cuvex_id,
                        principalSchema: "materials",
                        principalTable: "cuvex_course_version",
                        principalColumn: "cuvex_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "UQ_cumed_cuvex_id_cumed_media_id",
                schema: "materials",
                table: "cumed_course_version_media",
                columns: new[] { "cuvex_id", "cumed_media_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_curef_cuvex_id",
                schema: "materials",
                table: "curef_course_version_reference",
                column: "cuvex_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "cumed_course_version_media",
                schema: "materials");

            migrationBuilder.DropTable(
                name: "curef_course_version_reference",
                schema: "materials");
        }
    }
}
