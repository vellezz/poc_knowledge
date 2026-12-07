using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Media.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "media");

            migrationBuilder.CreateTable(
                name: "mfile_media_file",
                schema: "media",
                columns: table => new
                {
                    mfile_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    mfile_kind = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    mfile_content_type = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    mfile_size_bytes = table.Column<long>(type: "bigint", nullable: false),
                    mfile_storage_key = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    mfile_original_file_name = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    mfile_created_by = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    mfile_created_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    mfile_deleted_at = table.Column<DateTime>(type: "datetime2", nullable: true),
                    mfile_row_version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_mfile_media_file", x => x.mfile_id);
                    table.CheckConstraint("CK_mfile_mfile_kind", "mfile_kind IN ('image', 'audio', 'attachment')");
                });

            migrationBuilder.CreateTable(
                name: "mtext_media_file_text",
                schema: "media",
                columns: table => new
                {
                    mtext_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    mtext_language = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    mtext_alt = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    mtext_caption = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    mtext_transcript = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    mtext_subtitles_storage_key = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    mfile_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_mtext_media_file_text", x => x.mtext_id);
                    table.ForeignKey(
                        name: "FK_mtext_mfile_id",
                        column: x => x.mfile_id,
                        principalSchema: "media",
                        principalTable: "mfile_media_file",
                        principalColumn: "mfile_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_mfile_mfile_created_at_mfile_id",
                schema: "media",
                table: "mfile_media_file",
                columns: new[] { "mfile_created_at", "mfile_id" },
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "UQ_mtext_mfile_id_mtext_language",
                schema: "media",
                table: "mtext_media_file_text",
                columns: new[] { "mfile_id", "mtext_language" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "mtext_media_file_text",
                schema: "media");

            migrationBuilder.DropTable(
                name: "mfile_media_file",
                schema: "media");
        }
    }
}
