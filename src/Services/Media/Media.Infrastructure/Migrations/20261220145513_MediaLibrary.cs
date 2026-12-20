using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Media.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class MediaLibrary : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Until now a deleted file lost its objects at once and only its row stayed. Such rows would show up in the bin
            // with nothing to restore, so they go (their texts with them, by the cascade).
            migrationBuilder.Sql("DELETE FROM [media].[mfile_media_file] WHERE [mfile_deleted_at] IS NOT NULL;");

            migrationBuilder.AddColumn<string>(
                name: "mfile_author",
                schema: "media",
                table: "mfile_media_file",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "mfile_deleted_by",
                schema: "media",
                table: "mfile_media_file",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "mfile_duration_seconds",
                schema: "media",
                table: "mfile_media_file",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "mfile_focal_x",
                schema: "media",
                table: "mfile_media_file",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "mfile_focal_y",
                schema: "media",
                table: "mfile_media_file",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "mfile_license",
                schema: "media",
                table: "mfile_media_file",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "mfile_rights_expire_on",
                schema: "media",
                table: "mfile_media_file",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "mfile_source",
                schema: "media",
                table: "mfile_media_file",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "mlabl_media_file_label",
                schema: "media",
                columns: table => new
                {
                    mlabl_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    mlabl_name = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    mfile_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_mlabl_media_file_label", x => x.mlabl_id);
                    table.ForeignKey(
                        name: "FK_mlabl_mfile_id",
                        column: x => x.mfile_id,
                        principalSchema: "media",
                        principalTable: "mfile_media_file",
                        principalColumn: "mfile_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "mvers_media_file_version",
                schema: "media",
                columns: table => new
                {
                    mvers_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    mvers_storage_key = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    mvers_content_type = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    mvers_size_bytes = table.Column<long>(type: "bigint", nullable: false),
                    mvers_file_name = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    mvers_replaced_by = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    mvers_replaced_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    mfile_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_mvers_media_file_version", x => x.mvers_id);
                    table.ForeignKey(
                        name: "FK_mvers_mfile_id",
                        column: x => x.mfile_id,
                        principalSchema: "media",
                        principalTable: "mfile_media_file",
                        principalColumn: "mfile_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_mlabl_mlabl_name",
                schema: "media",
                table: "mlabl_media_file_label",
                column: "mlabl_name");

            migrationBuilder.CreateIndex(
                name: "UQ_mlabl_mfile_id_mlabl_name",
                schema: "media",
                table: "mlabl_media_file_label",
                columns: new[] { "mfile_id", "mlabl_name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_mvers_mfile_id",
                schema: "media",
                table: "mvers_media_file_version",
                column: "mfile_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "mlabl_media_file_label",
                schema: "media");

            migrationBuilder.DropTable(
                name: "mvers_media_file_version",
                schema: "media");

            migrationBuilder.DropColumn(
                name: "mfile_author",
                schema: "media",
                table: "mfile_media_file");

            migrationBuilder.DropColumn(
                name: "mfile_deleted_by",
                schema: "media",
                table: "mfile_media_file");

            migrationBuilder.DropColumn(
                name: "mfile_duration_seconds",
                schema: "media",
                table: "mfile_media_file");

            migrationBuilder.DropColumn(
                name: "mfile_focal_x",
                schema: "media",
                table: "mfile_media_file");

            migrationBuilder.DropColumn(
                name: "mfile_focal_y",
                schema: "media",
                table: "mfile_media_file");

            migrationBuilder.DropColumn(
                name: "mfile_license",
                schema: "media",
                table: "mfile_media_file");

            migrationBuilder.DropColumn(
                name: "mfile_rights_expire_on",
                schema: "media",
                table: "mfile_media_file");

            migrationBuilder.DropColumn(
                name: "mfile_source",
                schema: "media",
                table: "mfile_media_file");
        }
    }
}
