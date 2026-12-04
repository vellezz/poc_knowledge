using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Materials.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class CourseVersionBody : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "cuvex_body_format_version",
                schema: "materials",
                table: "cuvex_course_version",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<string>(
                name: "cuvex_body_markdown",
                schema: "materials",
                table: "cuvex_course_version",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "cuvex_body_format_version",
                schema: "materials",
                table: "cuvex_course_version");

            migrationBuilder.DropColumn(
                name: "cuvex_body_markdown",
                schema: "materials",
                table: "cuvex_course_version");
        }
    }
}
