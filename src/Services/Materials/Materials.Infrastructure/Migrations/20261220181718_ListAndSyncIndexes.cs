using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Materials.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ListAndSyncIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_cuvex_courx_id",
                schema: "materials",
                table: "cuvex_course_version");

            migrationBuilder.DropIndex(
                name: "IX_covex_contx_id",
                schema: "materials",
                table: "covex_content_version");

            migrationBuilder.CreateIndex(
                name: "IX_cvmed_cvmed_media_id",
                schema: "materials",
                table: "cvmed_content_version_media",
                column: "cvmed_media_id");

            migrationBuilder.CreateIndex(
                name: "IX_cuvex_courx_id",
                schema: "materials",
                table: "cuvex_course_version",
                column: "courx_id")
                .Annotation("SqlServer:Include", new[] { "cuvex_language", "cuvex_state", "cuvex_version_no", "cuvex_title", "cuvex_review_due_at", "cuvex_id_source" });

            migrationBuilder.CreateIndex(
                name: "IX_cuvex_cuvex_review_due_at",
                schema: "materials",
                table: "cuvex_course_version",
                column: "cuvex_review_due_at",
                filter: "[cuvex_state] = 'published' AND [cuvex_review_due_at] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_cuvex_cuvex_row_version",
                schema: "materials",
                table: "cuvex_course_version",
                column: "cuvex_row_version");

            migrationBuilder.CreateIndex(
                name: "IX_cuvex_cuvex_state_courx_id",
                schema: "materials",
                table: "cuvex_course_version",
                columns: new[] { "cuvex_state", "courx_id" });

            migrationBuilder.CreateIndex(
                name: "IX_cumed_cumed_media_id",
                schema: "materials",
                table: "cumed_course_version_media",
                column: "cumed_media_id");

            migrationBuilder.CreateIndex(
                name: "IX_covex_contx_id",
                schema: "materials",
                table: "covex_content_version",
                column: "contx_id")
                .Annotation("SqlServer:Include", new[] { "covex_language", "covex_state", "covex_version_no", "covex_title", "covex_review_due_at", "covex_id_source" });

            migrationBuilder.CreateIndex(
                name: "IX_covex_covex_review_due_at",
                schema: "materials",
                table: "covex_content_version",
                column: "covex_review_due_at",
                filter: "[covex_state] = 'published' AND [covex_review_due_at] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_covex_covex_row_version",
                schema: "materials",
                table: "covex_content_version",
                column: "covex_row_version");

            migrationBuilder.CreateIndex(
                name: "IX_covex_covex_state_contx_id",
                schema: "materials",
                table: "covex_content_version",
                columns: new[] { "covex_state", "contx_id" });

            migrationBuilder.CreateIndex(
                name: "IX_courx_courx_updated_at_courx_id",
                schema: "materials",
                table: "courx_course",
                columns: new[] { "courx_updated_at", "courx_id" },
                filter: "[courx_is_deleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_contx_contx_updated_at_contx_id",
                schema: "materials",
                table: "contx_content",
                columns: new[] { "contx_updated_at", "contx_id" },
                filter: "[contx_is_deleted] = 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_cvmed_cvmed_media_id",
                schema: "materials",
                table: "cvmed_content_version_media");

            migrationBuilder.DropIndex(
                name: "IX_cuvex_courx_id",
                schema: "materials",
                table: "cuvex_course_version");

            migrationBuilder.DropIndex(
                name: "IX_cuvex_cuvex_review_due_at",
                schema: "materials",
                table: "cuvex_course_version");

            migrationBuilder.DropIndex(
                name: "IX_cuvex_cuvex_row_version",
                schema: "materials",
                table: "cuvex_course_version");

            migrationBuilder.DropIndex(
                name: "IX_cuvex_cuvex_state_courx_id",
                schema: "materials",
                table: "cuvex_course_version");

            migrationBuilder.DropIndex(
                name: "IX_cumed_cumed_media_id",
                schema: "materials",
                table: "cumed_course_version_media");

            migrationBuilder.DropIndex(
                name: "IX_covex_contx_id",
                schema: "materials",
                table: "covex_content_version");

            migrationBuilder.DropIndex(
                name: "IX_covex_covex_review_due_at",
                schema: "materials",
                table: "covex_content_version");

            migrationBuilder.DropIndex(
                name: "IX_covex_covex_row_version",
                schema: "materials",
                table: "covex_content_version");

            migrationBuilder.DropIndex(
                name: "IX_covex_covex_state_contx_id",
                schema: "materials",
                table: "covex_content_version");

            migrationBuilder.DropIndex(
                name: "IX_courx_courx_updated_at_courx_id",
                schema: "materials",
                table: "courx_course");

            migrationBuilder.DropIndex(
                name: "IX_contx_contx_updated_at_contx_id",
                schema: "materials",
                table: "contx_content");

            migrationBuilder.CreateIndex(
                name: "IX_cuvex_courx_id",
                schema: "materials",
                table: "cuvex_course_version",
                column: "courx_id");

            migrationBuilder.CreateIndex(
                name: "IX_covex_contx_id",
                schema: "materials",
                table: "covex_content_version",
                column: "contx_id");
        }
    }
}
