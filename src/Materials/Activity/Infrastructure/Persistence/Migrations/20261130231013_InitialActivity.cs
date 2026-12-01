using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Materials.Activity.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialActivity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "activity");

            migrationBuilder.CreateTable(
                name: "aoutb_outbox_message",
                schema: "activity",
                columns: table => new
                {
                    aoutb_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    aoutb_type = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    aoutb_payload = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    aoutb_created_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    aoutb_published_at = table.Column<DateTime>(type: "datetime2", nullable: true),
                    aoutb_handled_at = table.Column<DateTime>(type: "datetime2", nullable: true),
                    aoutb_sent_at = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_aoutb_outbox_message", x => x.aoutb_id);
                });

            migrationBuilder.CreateTable(
                name: "blkst_block_state",
                schema: "activity",
                columns: table => new
                {
                    blkst_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    blkst_user_id = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    blkst_content_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    blkst_block_id = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    blkst_item_id = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    blkst_done = table.Column<bool>(type: "bit", nullable: false),
                    blkst_at = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_blkst_block_state", x => x.blkst_id);
                });

            migrationBuilder.CreateTable(
                name: "crate_content_rating",
                schema: "activity",
                columns: table => new
                {
                    crate_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    crate_user_id = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    crate_content_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    crate_rating = table.Column<int>(type: "int", nullable: false),
                    crate_at = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crate_content_rating", x => x.crate_id);
                    table.CheckConstraint("CK_crate_crate_rating", "[crate_rating] BETWEEN 1 AND 5");
                });

            migrationBuilder.CreateTable(
                name: "enrol_enrollment",
                schema: "activity",
                columns: table => new
                {
                    enrol_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    enrol_user_id = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    enrol_course_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    enrol_course_version_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    enrol_last_lesson_id = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    enrol_enrolled_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    enrol_completed_at = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_enrol_enrollment", x => x.enrol_id);
                });

            migrationBuilder.CreateTable(
                name: "favor_favorite",
                schema: "activity",
                columns: table => new
                {
                    favor_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    favor_user_id = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    favor_content_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    favor_added_at = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_favor_favorite", x => x.favor_id);
                });

            migrationBuilder.CreateTable(
                name: "pcevt_processed_client_event",
                schema: "activity",
                columns: table => new
                {
                    pcevt_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    pcevt_user_id = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    pcevt_client_event_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    pcevt_received_at = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_pcevt_processed_client_event", x => x.pcevt_id);
                });

            migrationBuilder.CreateTable(
                name: "ucpos_user_content_position",
                schema: "activity",
                columns: table => new
                {
                    ucpos_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ucpos_user_id = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    ucpos_content_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ucpos_language = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    ucpos_position = table.Column<int>(type: "int", nullable: false),
                    ucpos_updated_at = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ucpos_user_content_position", x => x.ucpos_id);
                    table.CheckConstraint("CK_ucpos_ucpos_position", "[ucpos_position] >= 0");
                });

            migrationBuilder.CreateTable(
                name: "ucsta_user_content_state",
                schema: "activity",
                columns: table => new
                {
                    ucsta_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ucsta_user_id = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    ucsta_content_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ucsta_last_version_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ucsta_progress_percent = table.Column<int>(type: "int", nullable: false),
                    ucsta_max_position = table.Column<int>(type: "int", nullable: false),
                    ucsta_time_spent_sec = table.Column<long>(type: "bigint", nullable: false),
                    ucsta_status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    ucsta_first_opened_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ucsta_last_activity_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ucsta_completed_at = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ucsta_client_updated_at = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ucsta_user_content_state", x => x.ucsta_id);
                    table.CheckConstraint("CK_ucsta_ucsta_max_position", "[ucsta_max_position] >= 0");
                    table.CheckConstraint("CK_ucsta_ucsta_progress_percent", "[ucsta_progress_percent] BETWEEN 0 AND 100");
                    table.CheckConstraint("CK_ucsta_ucsta_status", "[ucsta_status] IN ('started', 'completed')");
                    table.CheckConstraint("CK_ucsta_ucsta_time_spent_sec", "[ucsta_time_spent_sec] >= 0");
                });

            migrationBuilder.CreateTable(
                name: "uqcom_user_quiz_completion",
                schema: "activity",
                columns: table => new
                {
                    uqcom_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    uqcom_user_id = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    uqcom_quiz_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    uqcom_completed_at = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_uqcom_user_quiz_completion", x => x.uqcom_id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_aoutb_aoutb_created_at",
                schema: "activity",
                table: "aoutb_outbox_message",
                column: "aoutb_created_at",
                filter: "[aoutb_sent_at] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_aoutb_aoutb_created_at_unhandled",
                schema: "activity",
                table: "aoutb_outbox_message",
                column: "aoutb_created_at",
                filter: "[aoutb_handled_at] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_aoutb_aoutb_created_at_unpublished",
                schema: "activity",
                table: "aoutb_outbox_message",
                column: "aoutb_created_at",
                filter: "[aoutb_published_at] IS NULL");

            migrationBuilder.CreateIndex(
                name: "UQ_blkst_blkst_user_id_blkst_content_id_blkst_block_id_blkst_item_id",
                schema: "activity",
                table: "blkst_block_state",
                columns: new[] { "blkst_user_id", "blkst_content_id", "blkst_block_id", "blkst_item_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_crate_crate_user_id_crate_content_id",
                schema: "activity",
                table: "crate_content_rating",
                columns: new[] { "crate_user_id", "crate_content_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_enrol_enrol_user_id_enrol_course_id",
                schema: "activity",
                table: "enrol_enrollment",
                columns: new[] { "enrol_user_id", "enrol_course_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_favor_favor_user_id_favor_content_id",
                schema: "activity",
                table: "favor_favorite",
                columns: new[] { "favor_user_id", "favor_content_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_pcevt_pcevt_user_id_pcevt_client_event_id",
                schema: "activity",
                table: "pcevt_processed_client_event",
                columns: new[] { "pcevt_user_id", "pcevt_client_event_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_ucpos_ucpos_user_id_ucpos_content_id_ucpos_language",
                schema: "activity",
                table: "ucpos_user_content_position",
                columns: new[] { "ucpos_user_id", "ucpos_content_id", "ucpos_language" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_ucsta_ucsta_user_id_ucsta_content_id",
                schema: "activity",
                table: "ucsta_user_content_state",
                columns: new[] { "ucsta_user_id", "ucsta_content_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_uqcom_uqcom_user_id_uqcom_quiz_id",
                schema: "activity",
                table: "uqcom_user_quiz_completion",
                columns: new[] { "uqcom_user_id", "uqcom_quiz_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "aoutb_outbox_message",
                schema: "activity");

            migrationBuilder.DropTable(
                name: "blkst_block_state",
                schema: "activity");

            migrationBuilder.DropTable(
                name: "crate_content_rating",
                schema: "activity");

            migrationBuilder.DropTable(
                name: "enrol_enrollment",
                schema: "activity");

            migrationBuilder.DropTable(
                name: "favor_favorite",
                schema: "activity");

            migrationBuilder.DropTable(
                name: "pcevt_processed_client_event",
                schema: "activity");

            migrationBuilder.DropTable(
                name: "ucpos_user_content_position",
                schema: "activity");

            migrationBuilder.DropTable(
                name: "ucsta_user_content_state",
                schema: "activity");

            migrationBuilder.DropTable(
                name: "uqcom_user_quiz_completion",
                schema: "activity");
        }
    }
}
