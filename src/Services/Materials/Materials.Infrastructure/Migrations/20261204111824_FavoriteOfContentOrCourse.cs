using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Materials.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class FavoriteOfContentOrCourse : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UQ_favor_favor_user_id_favor_content_id",
                schema: "materials",
                table: "favor_favorite");

            migrationBuilder.RenameColumn(
                name: "favor_content_id",
                schema: "materials",
                table: "favor_favorite",
                newName: "favor_subject_id");

            migrationBuilder.AddColumn<string>(
                name: "favor_kind",
                schema: "materials",
                table: "favor_favorite",
                type: "nvarchar(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "content");

            migrationBuilder.CreateIndex(
                name: "UQ_favor_favor_user_id_favor_kind_favor_subject_id",
                schema: "materials",
                table: "favor_favorite",
                columns: new[] { "favor_user_id", "favor_kind", "favor_subject_id" },
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_favor_favor_kind",
                schema: "materials",
                table: "favor_favorite",
                sql: "[favor_kind] IN ('content', 'course')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UQ_favor_favor_user_id_favor_kind_favor_subject_id",
                schema: "materials",
                table: "favor_favorite");

            migrationBuilder.DropCheckConstraint(
                name: "CK_favor_favor_kind",
                schema: "materials",
                table: "favor_favorite");

            migrationBuilder.DropColumn(
                name: "favor_kind",
                schema: "materials",
                table: "favor_favorite");

            migrationBuilder.RenameColumn(
                name: "favor_subject_id",
                schema: "materials",
                table: "favor_favorite",
                newName: "favor_content_id");

            migrationBuilder.CreateIndex(
                name: "UQ_favor_favor_user_id_favor_content_id",
                schema: "materials",
                table: "favor_favorite",
                columns: new[] { "favor_user_id", "favor_content_id" },
                unique: true);
        }
    }
}
