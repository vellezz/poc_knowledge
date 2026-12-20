using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Materials.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ScheduledPublication : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "cuvex_publish_at",
                schema: "materials",
                table: "cuvex_course_version",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "cuvex_publish_by",
                schema: "materials",
                table: "cuvex_course_version",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "covex_publish_at",
                schema: "materials",
                table: "covex_content_version",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "covex_publish_by",
                schema: "materials",
                table: "covex_content_version",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_cuvex_cuvex_publish_at",
                schema: "materials",
                table: "cuvex_course_version",
                column: "cuvex_publish_at",
                filter: "[cuvex_publish_at] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_covex_covex_publish_at",
                schema: "materials",
                table: "covex_content_version",
                column: "covex_publish_at",
                filter: "[covex_publish_at] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_cuvex_cuvex_publish_at",
                schema: "materials",
                table: "cuvex_course_version");

            migrationBuilder.DropIndex(
                name: "IX_covex_covex_publish_at",
                schema: "materials",
                table: "covex_content_version");

            migrationBuilder.DropColumn(
                name: "cuvex_publish_at",
                schema: "materials",
                table: "cuvex_course_version");

            migrationBuilder.DropColumn(
                name: "cuvex_publish_by",
                schema: "materials",
                table: "cuvex_course_version");

            migrationBuilder.DropColumn(
                name: "covex_publish_at",
                schema: "materials",
                table: "covex_content_version");

            migrationBuilder.DropColumn(
                name: "covex_publish_by",
                schema: "materials",
                table: "covex_content_version");
        }
    }
}
