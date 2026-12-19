using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Media.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class VimeoVideos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_mfile_mfile_kind",
                schema: "media",
                table: "mfile_media_file");

            migrationBuilder.AddColumn<int>(
                name: "mfile_vimeo_attempts",
                schema: "media",
                table: "mfile_media_file",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "mfile_vimeo_id",
                schema: "media",
                table: "mfile_media_file",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "mfile_vimeo_next_check_at",
                schema: "media",
                table: "mfile_media_file",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "mfile_vimeo_state",
                schema: "media",
                table: "mfile_media_file",
                type: "nvarchar(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_mfile_mfile_vimeo_next_check_at",
                schema: "media",
                table: "mfile_media_file",
                column: "mfile_vimeo_next_check_at",
                filter: "[mfile_vimeo_next_check_at] IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_mfile_mfile_kind",
                schema: "media",
                table: "mfile_media_file",
                sql: "mfile_kind IN ('image', 'audio', 'attachment', 'video')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_mfile_mfile_vimeo_next_check_at",
                schema: "media",
                table: "mfile_media_file");

            migrationBuilder.DropCheckConstraint(
                name: "CK_mfile_mfile_kind",
                schema: "media",
                table: "mfile_media_file");

            migrationBuilder.DropColumn(
                name: "mfile_vimeo_attempts",
                schema: "media",
                table: "mfile_media_file");

            migrationBuilder.DropColumn(
                name: "mfile_vimeo_id",
                schema: "media",
                table: "mfile_media_file");

            migrationBuilder.DropColumn(
                name: "mfile_vimeo_next_check_at",
                schema: "media",
                table: "mfile_media_file");

            migrationBuilder.DropColumn(
                name: "mfile_vimeo_state",
                schema: "media",
                table: "mfile_media_file");

            migrationBuilder.AddCheckConstraint(
                name: "CK_mfile_mfile_kind",
                schema: "media",
                table: "mfile_media_file",
                sql: "mfile_kind IN ('image', 'audio', 'attachment')");
        }
    }
}
