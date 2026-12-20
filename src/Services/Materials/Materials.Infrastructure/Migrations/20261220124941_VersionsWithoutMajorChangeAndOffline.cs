using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Materials.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class VersionsWithoutMajorChangeAndOffline : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "cuvex_is_major_change",
                schema: "materials",
                table: "cuvex_course_version")
                .Annotation("Relational:DefaultConstraintName", "DF_cuvex_cuvex_is_major_change");

            migrationBuilder.DropColumn(
                name: "covex_allow_offline",
                schema: "materials",
                table: "covex_content_version")
                .Annotation("Relational:DefaultConstraintName", "DF_covex_covex_allow_offline");

            migrationBuilder.DropColumn(
                name: "covex_is_major_change",
                schema: "materials",
                table: "covex_content_version")
                .Annotation("Relational:DefaultConstraintName", "DF_covex_covex_is_major_change");

            migrationBuilder.DropColumn(
                name: "covex_offline_size_bytes",
                schema: "materials",
                table: "covex_content_version");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "cuvex_is_major_change",
                schema: "materials",
                table: "cuvex_course_version",
                type: "bit",
                nullable: false,
                defaultValue: false)
                .Annotation("Relational:DefaultConstraintName", "DF_cuvex_cuvex_is_major_change");

            migrationBuilder.AddColumn<bool>(
                name: "covex_allow_offline",
                schema: "materials",
                table: "covex_content_version",
                type: "bit",
                nullable: false,
                defaultValue: false)
                .Annotation("Relational:DefaultConstraintName", "DF_covex_covex_allow_offline");

            migrationBuilder.AddColumn<bool>(
                name: "covex_is_major_change",
                schema: "materials",
                table: "covex_content_version",
                type: "bit",
                nullable: false,
                defaultValue: false)
                .Annotation("Relational:DefaultConstraintName", "DF_covex_covex_is_major_change");

            migrationBuilder.AddColumn<long>(
                name: "covex_offline_size_bytes",
                schema: "materials",
                table: "covex_content_version",
                type: "bigint",
                nullable: true);
        }
    }
}
