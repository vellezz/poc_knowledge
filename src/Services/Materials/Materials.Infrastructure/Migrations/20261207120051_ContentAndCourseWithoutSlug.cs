using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Materials.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ContentAndCourseWithoutSlug : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UQ_courx_courx_slug",
                schema: "materials",
                table: "courx_course");

            migrationBuilder.DropIndex(
                name: "UQ_contx_contx_slug",
                schema: "materials",
                table: "contx_content");

            migrationBuilder.DropColumn(
                name: "courx_slug",
                schema: "materials",
                table: "courx_course");

            migrationBuilder.DropColumn(
                name: "contx_slug",
                schema: "materials",
                table: "contx_content");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "courx_slug",
                schema: "materials",
                table: "courx_course",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "contx_slug",
                schema: "materials",
                table: "contx_content",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "UQ_courx_courx_slug",
                schema: "materials",
                table: "courx_course",
                column: "courx_slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_contx_contx_slug",
                schema: "materials",
                table: "contx_content",
                column: "contx_slug",
                unique: true);
        }
    }
}
