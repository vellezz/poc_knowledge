using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Materials.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ContentTypeWithoutLesson : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_contx_contx_type",
                schema: "materials",
                table: "contx_content");

            migrationBuilder.AddCheckConstraint(
                name: "CK_contx_contx_type",
                schema: "materials",
                table: "contx_content",
                sql: "[contx_type] IN ('article', 'audio', 'video')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_contx_contx_type",
                schema: "materials",
                table: "contx_content");

            migrationBuilder.AddCheckConstraint(
                name: "CK_contx_contx_type",
                schema: "materials",
                table: "contx_content",
                sql: "[contx_type] IN ('article', 'lesson', 'audio', 'video')");
        }
    }
}
