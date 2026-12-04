using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Materials.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ContentVersionBodyMarkdownOnly : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "covex_body_json",
                schema: "materials",
                table: "covex_content_version");

            migrationBuilder.DropColumn(
                name: "covex_body_schema_version",
                schema: "materials",
                table: "covex_content_version");

            migrationBuilder.DropColumn(
                name: "covex_body_text",
                schema: "materials",
                table: "covex_content_version");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "covex_body_json",
                schema: "materials",
                table: "covex_content_version",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "covex_body_schema_version",
                schema: "materials",
                table: "covex_content_version",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "covex_body_text",
                schema: "materials",
                table: "covex_content_version",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");
        }
    }
}
