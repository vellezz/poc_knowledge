using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Materials.Infrastructure.Migrations
{
    /// <summary>
    /// Schemat <c>materials</c> serwisu od zera: materiały, kursy i ich wersje, słowniki (z językami i experience
    /// początkowymi), dziennik obiegu, biblioteka użytkownika (postęp z pozycjami w językach, wiersz szeregujący użytkownika,
    /// ulubione, oceny, listy, zapisy, quizy, znaczniki zdarzeń klienta) oraz outbox i inbox MassTransit (<c>OutboxMessage</c>,
    /// <c>OutboxState</c>, <c>InboxState</c>). Every experience and language code column references its dictionary code
    /// (<c>ON DELETE NO ACTION</c>).
    /// </summary>
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "materials");

            migrationBuilder.CreateTable(
                name: "blkst_block_state",
                schema: "materials",
                columns: table => new
                {
                    blkst_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    blkst_user_id = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    blkst_content_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    blkst_block_id = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    blkst_item_id = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    blkst_done = table.Column<bool>(type: "bit", nullable: false),
                    blkst_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    blkst_row_version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_blkst_block_state", x => x.blkst_id);
                });

            migrationBuilder.CreateTable(
                name: "contx_content",
                schema: "materials",
                columns: table => new
                {
                    contx_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    contx_slug = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    contx_type = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    contx_created_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    contx_updated_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    contx_last_published_at = table.Column<DateTime>(type: "datetime2", nullable: true),
                    contx_is_deleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false)
                        .Annotation("Relational:DefaultConstraintName", "DF_contx_contx_is_deleted"),
                    contx_row_version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_contx_content", x => x.contx_id);
                    table.CheckConstraint("CK_contx_contx_type", "[contx_type] IN ('article', 'lesson', 'audio', 'video')");
                });

            migrationBuilder.CreateTable(
                name: "courx_course",
                schema: "materials",
                columns: table => new
                {
                    courx_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    courx_slug = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    courx_created_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    courx_updated_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    courx_last_published_at = table.Column<DateTime>(type: "datetime2", nullable: true),
                    courx_is_deleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false)
                        .Annotation("Relational:DefaultConstraintName", "DF_courx_courx_is_deleted"),
                    courx_row_version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_courx_course", x => x.courx_id);
                });

            migrationBuilder.CreateTable(
                name: "crate_content_rating",
                schema: "materials",
                columns: table => new
                {
                    crate_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    crate_user_id = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    crate_content_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    crate_rating = table.Column<int>(type: "int", nullable: false),
                    crate_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    crate_row_version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crate_content_rating", x => x.crate_id);
                    table.CheckConstraint("CK_crate_crate_rating", "[crate_rating] BETWEEN 1 AND 5");
                });

            migrationBuilder.CreateTable(
                name: "enrol_enrollment",
                schema: "materials",
                columns: table => new
                {
                    enrol_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    enrol_user_id = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    enrol_course_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    enrol_course_version_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    enrol_last_lesson_id = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    enrol_enrolled_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    enrol_moved_at = table.Column<DateTime>(type: "datetime2", nullable: true),
                    enrol_completed_at = table.Column<DateTime>(type: "datetime2", nullable: true),
                    enrol_row_version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_enrol_enrollment", x => x.enrol_id);
                });

            migrationBuilder.CreateTable(
                name: "exper_experience",
                schema: "materials",
                columns: table => new
                {
                    exper_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    exper_code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    exper_name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_exper_experience", x => x.exper_id);
                    table.UniqueConstraint("UQ_exper_exper_code", x => x.exper_code);
                });

            migrationBuilder.CreateTable(
                name: "favor_favorite",
                schema: "materials",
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
                name: "InboxState",
                schema: "materials",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MessageId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ConsumerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LockId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true),
                    Received = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ReceiveCount = table.Column<int>(type: "int", nullable: false),
                    ExpirationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Consumed = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Delivered = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastSequenceNumber = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InboxState", x => x.Id);
                    table.UniqueConstraint("AK_InboxState_MessageId_ConsumerId", x => new { x.MessageId, x.ConsumerId });
                });

            migrationBuilder.CreateTable(
                name: "langu_language",
                schema: "materials",
                columns: table => new
                {
                    langu_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    langu_code = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    langu_name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    langu_collation = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_langu_language", x => x.langu_id);
                    table.UniqueConstraint("UQ_langu_langu_code", x => x.langu_code);
                });

            migrationBuilder.CreateTable(
                name: "lrner_learner",
                schema: "materials",
                columns: table => new
                {
                    lrner_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    lrner_user_id = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    lrner_last_touched_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    lrner_touch_count = table.Column<int>(type: "int", nullable: false),
                    lrner_row_version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_lrner_learner", x => x.lrner_id);
                });

            migrationBuilder.CreateTable(
                name: "OutboxState",
                schema: "materials",
                columns: table => new
                {
                    OutboxId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LockId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true),
                    Created = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Delivered = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastSequenceNumber = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OutboxState", x => x.OutboxId);
                });

            migrationBuilder.CreateTable(
                name: "pcevt_processed_client_event",
                schema: "materials",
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
                name: "ucsta_user_content_state",
                schema: "materials",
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
                    ucsta_reading_threshold_met_at = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ucsta_completed_at = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ucsta_client_updated_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ucsta_row_version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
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
                schema: "materials",
                columns: table => new
                {
                    uqcom_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    uqcom_user_id = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    uqcom_quiz_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    uqcom_completed_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    uqcom_row_version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_uqcom_user_quiz_completion", x => x.uqcom_id);
                });

            migrationBuilder.CreateTable(
                name: "wflog_workflow_log",
                schema: "materials",
                columns: table => new
                {
                    wflog_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    wflog_version_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    wflog_subject_kind = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    wflog_from_state = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                    wflog_to_state = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    wflog_user_id = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    wflog_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    wflog_comment = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_wflog_workflow_log", x => x.wflog_id);
                    table.CheckConstraint("CK_wflog_wflog_from_state", "[wflog_from_state] IN ('draft', 'in_review', 'approved', 'published', 'withdrawn')");
                    table.CheckConstraint("CK_wflog_wflog_subject_kind", "[wflog_subject_kind] IN ('content', 'course')");
                    table.CheckConstraint("CK_wflog_wflog_to_state", "[wflog_to_state] IN ('draft', 'in_review', 'approved', 'published', 'withdrawn')");
                });

            migrationBuilder.CreateTable(
                name: "covex_content_version",
                schema: "materials",
                columns: table => new
                {
                    covex_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    contx_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    covex_min_app_version = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    covex_allow_offline = table.Column<bool>(type: "bit", nullable: false, defaultValue: false)
                        .Annotation("Relational:DefaultConstraintName", "DF_covex_covex_allow_offline"),
                    covex_offline_size_bytes = table.Column<long>(type: "bigint", nullable: true),
                    covex_body_format_version = table.Column<int>(type: "int", nullable: false),
                    covex_body_json = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    covex_body_markdown = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    covex_body_schema_version = table.Column<int>(type: "int", nullable: false),
                    covex_body_text = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    covex_completion_min_sec = table.Column<int>(type: "int", nullable: true),
                    covex_completion_percent = table.Column<int>(type: "int", nullable: true),
                    covex_language = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    covex_version_no = table.Column<int>(type: "int", nullable: false),
                    covex_state = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    covex_title = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    covex_summary = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    covex_duration_sec = table.Column<int>(type: "int", nullable: true),
                    covex_level = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    covex_age_band = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    covex_review_comment = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    covex_published_at = table.Column<DateTime>(type: "datetime2", nullable: true),
                    covex_review_due_at = table.Column<DateOnly>(type: "date", nullable: true),
                    covex_is_major_change = table.Column<bool>(type: "bit", nullable: false, defaultValue: false)
                        .Annotation("Relational:DefaultConstraintName", "DF_covex_covex_is_major_change"),
                    covex_id_source = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    covex_row_version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_covex_content_version", x => x.covex_id);
                    table.CheckConstraint("CK_covex_covex_state", "[covex_state] IN ('draft', 'in_review', 'approved', 'published', 'withdrawn')");
                    table.ForeignKey(
                        name: "FK_covex_contx_id",
                        column: x => x.contx_id,
                        principalSchema: "materials",
                        principalTable: "contx_content",
                        principalColumn: "contx_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_covex_covex_id_source",
                        column: x => x.covex_id_source,
                        principalSchema: "materials",
                        principalTable: "covex_content_version",
                        principalColumn: "covex_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_covex_langu_code",
                        column: x => x.covex_language,
                        principalSchema: "materials",
                        principalTable: "langu_language",
                        principalColumn: "langu_code");
                });

            migrationBuilder.CreateTable(
                name: "cuvex_course_version",
                schema: "materials",
                columns: table => new
                {
                    cuvex_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    courx_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    cuvex_language = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    cuvex_version_no = table.Column<int>(type: "int", nullable: false),
                    cuvex_state = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    cuvex_title = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    cuvex_summary = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    cuvex_duration_sec = table.Column<int>(type: "int", nullable: true),
                    cuvex_level = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    cuvex_age_band = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    cuvex_review_comment = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    cuvex_published_at = table.Column<DateTime>(type: "datetime2", nullable: true),
                    cuvex_review_due_at = table.Column<DateOnly>(type: "date", nullable: true),
                    cuvex_is_major_change = table.Column<bool>(type: "bit", nullable: false, defaultValue: false)
                        .Annotation("Relational:DefaultConstraintName", "DF_cuvex_cuvex_is_major_change"),
                    cuvex_id_source = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    cuvex_row_version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cuvex_course_version", x => x.cuvex_id);
                    table.CheckConstraint("CK_cuvex_cuvex_state", "[cuvex_state] IN ('draft', 'in_review', 'approved', 'published', 'withdrawn')");
                    table.ForeignKey(
                        name: "FK_cuvex_courx_id",
                        column: x => x.courx_id,
                        principalSchema: "materials",
                        principalTable: "courx_course",
                        principalColumn: "courx_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_cuvex_cuvex_id_source",
                        column: x => x.cuvex_id_source,
                        principalSchema: "materials",
                        principalTable: "cuvex_course_version",
                        principalColumn: "cuvex_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_cuvex_langu_code",
                        column: x => x.cuvex_language,
                        principalSchema: "materials",
                        principalTable: "langu_language",
                        principalColumn: "langu_code");
                });

            migrationBuilder.CreateTable(
                name: "persx_person",
                schema: "materials",
                columns: table => new
                {
                    persx_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    persx_code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    persx_language = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    persx_name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    persx_title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    persx_bio = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    persx_photo_media_id = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_persx_person", x => x.persx_id);
                    table.ForeignKey(
                        name: "FK_persx_langu_code",
                        column: x => x.persx_language,
                        principalSchema: "materials",
                        principalTable: "langu_language",
                        principalColumn: "langu_code");
                });

            migrationBuilder.CreateTable(
                name: "tagxx_tag",
                schema: "materials",
                columns: table => new
                {
                    tagxx_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    tagxx_code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    tagxx_language = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    tagxx_name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tagxx_tag", x => x.tagxx_id);
                    table.ForeignKey(
                        name: "FK_tagxx_langu_code",
                        column: x => x.tagxx_language,
                        principalSchema: "materials",
                        principalTable: "langu_language",
                        principalColumn: "langu_code");
                });

            migrationBuilder.CreateTable(
                name: "termx_term",
                schema: "materials",
                columns: table => new
                {
                    termx_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    termx_code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    termx_language = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    termx_name = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    termx_definition = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    termx_updated_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    termx_is_deleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false)
                        .Annotation("Relational:DefaultConstraintName", "DF_termx_termx_is_deleted")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_termx_term", x => x.termx_id);
                    table.ForeignKey(
                        name: "FK_termx_langu_code",
                        column: x => x.termx_language,
                        principalSchema: "materials",
                        principalTable: "langu_language",
                        principalColumn: "langu_code");
                });

            migrationBuilder.CreateTable(
                name: "OutboxMessage",
                schema: "materials",
                columns: table => new
                {
                    SequenceNumber = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EnqueueTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SentTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Headers = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Properties = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    InboxMessageId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    InboxConsumerId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OutboxId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    MessageId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    MessageType = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Body = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConversationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CorrelationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    InitiatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SourceAddress = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    DestinationAddress = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    ResponseAddress = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    FaultAddress = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    ExpirationTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OutboxMessage", x => x.SequenceNumber);
                    table.ForeignKey(
                        name: "FK_OutboxMessage_InboxState_InboxMessageId_InboxConsumerId",
                        columns: x => new { x.InboxMessageId, x.InboxConsumerId },
                        principalSchema: "materials",
                        principalTable: "InboxState",
                        principalColumns: new[] { "MessageId", "ConsumerId" });
                    table.ForeignKey(
                        name: "FK_OutboxMessage_OutboxState_OutboxId",
                        column: x => x.OutboxId,
                        principalSchema: "materials",
                        principalTable: "OutboxState",
                        principalColumn: "OutboxId");
                });

            migrationBuilder.CreateTable(
                name: "ucpos_user_content_position",
                schema: "materials",
                columns: table => new
                {
                    ucpos_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ucpos_user_id = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    ucpos_content_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ucpos_language = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    ucpos_position = table.Column<int>(type: "int", nullable: false),
                    ucpos_updated_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ucsta_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ucpos_row_version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ucpos_user_content_position", x => x.ucpos_id);
                    table.CheckConstraint("CK_ucpos_ucpos_position", "[ucpos_position] >= 0");
                    table.ForeignKey(
                        name: "FK_ucpos_langu_code",
                        column: x => x.ucpos_language,
                        principalSchema: "materials",
                        principalTable: "langu_language",
                        principalColumn: "langu_code");
                    table.ForeignKey(
                        name: "FK_ucpos_ucsta_id",
                        column: x => x.ucsta_id,
                        principalSchema: "materials",
                        principalTable: "ucsta_user_content_state",
                        principalColumn: "ucsta_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "cvexp_content_version_experience",
                schema: "materials",
                columns: table => new
                {
                    cvexp_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    cvexp_experience_code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    covex_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cvexp_content_version_experience", x => x.cvexp_id);
                    table.ForeignKey(
                        name: "FK_cvexp_covex_id",
                        column: x => x.covex_id,
                        principalSchema: "materials",
                        principalTable: "covex_content_version",
                        principalColumn: "covex_id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_cvexp_exper_code",
                        column: x => x.cvexp_experience_code,
                        principalSchema: "materials",
                        principalTable: "exper_experience",
                        principalColumn: "exper_code");
                });

            migrationBuilder.CreateTable(
                name: "cvfol_content_version_follow_up",
                schema: "materials",
                columns: table => new
                {
                    cvfol_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    cvfol_order = table.Column<int>(type: "int", nullable: false),
                    cvfol_kind = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    cvfol_external_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    cvfol_label = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    cvfol_role = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    cvfol_required_for_completion = table.Column<bool>(type: "bit", nullable: false, defaultValue: false)
                        .Annotation("Relational:DefaultConstraintName", "DF_cvfol_cvfol_required_for_completion"),
                    covex_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cvfol_content_version_follow_up", x => x.cvfol_id);
                    table.CheckConstraint("CK_cvfol_cvfol_kind", "[cvfol_kind] IN ('quiz', 'exercise', 'test', 'tool')");
                    table.CheckConstraint("CK_cvfol_cvfol_role", "[cvfol_role] IN ('checks', 'suggests')");
                    table.ForeignKey(
                        name: "FK_cvfol_covex_id",
                        column: x => x.covex_id,
                        principalSchema: "materials",
                        principalTable: "covex_content_version",
                        principalColumn: "covex_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "cvmed_content_version_media",
                schema: "materials",
                columns: table => new
                {
                    cvmed_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    cvmed_media_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    covex_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cvmed_content_version_media", x => x.cvmed_id);
                    table.ForeignKey(
                        name: "FK_cvmed_covex_id",
                        column: x => x.covex_id,
                        principalSchema: "materials",
                        principalTable: "covex_content_version",
                        principalColumn: "covex_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "cvper_content_version_person",
                schema: "materials",
                columns: table => new
                {
                    cvper_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    cvper_person_code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    cvper_role = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    cvper_order = table.Column<int>(type: "int", nullable: false),
                    covex_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cvper_content_version_person", x => x.cvper_id);
                    table.CheckConstraint("CK_cvper_cvper_role", "[cvper_role] IN ('author', 'reviewer')");
                    table.ForeignKey(
                        name: "FK_cvper_covex_id",
                        column: x => x.covex_id,
                        principalSchema: "materials",
                        principalTable: "covex_content_version",
                        principalColumn: "covex_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "cvref_content_version_reference",
                schema: "materials",
                columns: table => new
                {
                    cvref_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    cvref_kind = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    cvref_external_id = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    cvref_code = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    cvref_placement = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    cvref_role = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                    cvref_required_for_completion = table.Column<bool>(type: "bit", nullable: false, defaultValue: false)
                        .Annotation("Relational:DefaultConstraintName", "DF_cvref_cvref_required_for_completion"),
                    covex_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cvref_content_version_reference", x => x.cvref_id);
                    table.CheckConstraint("CK_cvref_cvref_external_id_xor_code", "([cvref_external_id] IS NULL AND [cvref_code] IS NOT NULL) OR ([cvref_external_id] IS NOT NULL AND [cvref_code] IS NULL)");
                    table.CheckConstraint("CK_cvref_cvref_kind", "[cvref_kind] IN ('quiz', 'exercise', 'test', 'tool', 'content', 'term')");
                    table.CheckConstraint("CK_cvref_cvref_placement", "[cvref_placement] IN ('body', 'follow_up')");
                    table.CheckConstraint("CK_cvref_cvref_role", "[cvref_role] IN ('checks', 'suggests')");
                    table.ForeignKey(
                        name: "FK_cvref_covex_id",
                        column: x => x.covex_id,
                        principalSchema: "materials",
                        principalTable: "covex_content_version",
                        principalColumn: "covex_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "cvsrc_content_version_source",
                schema: "materials",
                columns: table => new
                {
                    cvsrc_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    cvsrc_code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    cvsrc_order = table.Column<int>(type: "int", nullable: false),
                    cvsrc_text = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    cvsrc_url = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    cvsrc_doi = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    covex_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cvsrc_content_version_source", x => x.cvsrc_id);
                    table.ForeignKey(
                        name: "FK_cvsrc_covex_id",
                        column: x => x.covex_id,
                        principalSchema: "materials",
                        principalTable: "covex_content_version",
                        principalColumn: "covex_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "cvtag_content_version_tag",
                schema: "materials",
                columns: table => new
                {
                    cvtag_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    cvtag_tag_code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    covex_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cvtag_content_version_tag", x => x.cvtag_id);
                    table.ForeignKey(
                        name: "FK_cvtag_covex_id",
                        column: x => x.covex_id,
                        principalSchema: "materials",
                        principalTable: "covex_content_version",
                        principalColumn: "covex_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "cuexp_course_version_experience",
                schema: "materials",
                columns: table => new
                {
                    cuexp_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    cuexp_experience_code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    cuvex_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cuexp_course_version_experience", x => x.cuexp_id);
                    table.ForeignKey(
                        name: "FK_cuexp_cuvex_id",
                        column: x => x.cuvex_id,
                        principalSchema: "materials",
                        principalTable: "cuvex_course_version",
                        principalColumn: "cuvex_id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_cuexp_exper_code",
                        column: x => x.cuexp_experience_code,
                        principalSchema: "materials",
                        principalTable: "exper_experience",
                        principalColumn: "exper_code");
                });

            migrationBuilder.CreateTable(
                name: "cumod_course_module",
                schema: "materials",
                columns: table => new
                {
                    cumod_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    cumod_order = table.Column<int>(type: "int", nullable: false),
                    cumod_title = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    cuvex_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cumod_course_module", x => x.cumod_id);
                    table.ForeignKey(
                        name: "FK_cumod_cuvex_id",
                        column: x => x.cuvex_id,
                        principalSchema: "materials",
                        principalTable: "cuvex_course_version",
                        principalColumn: "cuvex_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "cutag_course_version_tag",
                schema: "materials",
                columns: table => new
                {
                    cutag_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    cutag_tag_code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    cuvex_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cutag_course_version_tag", x => x.cutag_id);
                    table.ForeignKey(
                        name: "FK_cutag_cuvex_id",
                        column: x => x.cuvex_id,
                        principalSchema: "materials",
                        principalTable: "cuvex_course_version",
                        principalColumn: "cuvex_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "lesso_lesson",
                schema: "materials",
                columns: table => new
                {
                    lesso_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    contx_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    lesso_order = table.Column<int>(type: "int", nullable: false),
                    cumod_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_lesso_lesson", x => x.lesso_id);
                    table.ForeignKey(
                        name: "FK_lesso_contx_id",
                        column: x => x.contx_id,
                        principalSchema: "materials",
                        principalTable: "contx_content",
                        principalColumn: "contx_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_lesso_cumod_id",
                        column: x => x.cumod_id,
                        principalSchema: "materials",
                        principalTable: "cumod_course_module",
                        principalColumn: "cumod_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                schema: "materials",
                table: "exper_experience",
                columns: new[] { "exper_id", "exper_code", "exper_name" },
                values: new object[,]
                {
                    { new Guid("00000000-0000-7000-8000-0000000000e1"), "mental", "Mental" },
                    { new Guid("00000000-0000-7000-8000-0000000000e2"), "fizjo", "Fizjo" }
                });

            migrationBuilder.InsertData(
                schema: "materials",
                table: "langu_language",
                columns: new[] { "langu_id", "langu_code", "langu_collation", "langu_name" },
                values: new object[,]
                {
                    { new Guid("00000000-0000-7000-8000-00000000001a"), "pl", "Polish_100_CI_AI", "polski" },
                    { new Guid("00000000-0000-7000-8000-00000000001b"), "en", "Latin1_General_100_CI_AI", "English" }
                });

            migrationBuilder.CreateIndex(
                name: "UQ_blkst_blkst_user_id_blkst_content_id_blkst_block_id_blkst_item_id",
                schema: "materials",
                table: "blkst_block_state",
                columns: new[] { "blkst_user_id", "blkst_content_id", "blkst_block_id", "blkst_item_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_contx_contx_slug",
                schema: "materials",
                table: "contx_content",
                column: "contx_slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_courx_courx_slug",
                schema: "materials",
                table: "courx_course",
                column: "courx_slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_covex_contx_id",
                schema: "materials",
                table: "covex_content_version",
                column: "contx_id");

            migrationBuilder.CreateIndex(
                name: "IX_covex_covex_id_source",
                schema: "materials",
                table: "covex_content_version",
                column: "covex_id_source");

            migrationBuilder.CreateIndex(
                name: "IX_covex_covex_language",
                schema: "materials",
                table: "covex_content_version",
                column: "covex_language");

            migrationBuilder.CreateIndex(
                name: "UQ_covex_contx_id_covex_language_covex_state_published",
                schema: "materials",
                table: "covex_content_version",
                columns: new[] { "contx_id", "covex_language", "covex_state" },
                unique: true,
                filter: "[covex_state] = 'published'");

            migrationBuilder.CreateIndex(
                name: "UQ_covex_contx_id_covex_language_covex_version_no",
                schema: "materials",
                table: "covex_content_version",
                columns: new[] { "contx_id", "covex_language", "covex_version_no" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_crate_crate_user_id_crate_content_id",
                schema: "materials",
                table: "crate_content_rating",
                columns: new[] { "crate_user_id", "crate_content_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_cuexp_cuexp_experience_code",
                schema: "materials",
                table: "cuexp_course_version_experience",
                column: "cuexp_experience_code");

            migrationBuilder.CreateIndex(
                name: "UQ_cuexp_cuvex_id_cuexp_experience_code",
                schema: "materials",
                table: "cuexp_course_version_experience",
                columns: new[] { "cuvex_id", "cuexp_experience_code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_cumod_cuvex_id",
                schema: "materials",
                table: "cumod_course_module",
                column: "cuvex_id");

            migrationBuilder.CreateIndex(
                name: "UQ_cutag_cuvex_id_cutag_tag_code",
                schema: "materials",
                table: "cutag_course_version_tag",
                columns: new[] { "cuvex_id", "cutag_tag_code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_cuvex_courx_id",
                schema: "materials",
                table: "cuvex_course_version",
                column: "courx_id");

            migrationBuilder.CreateIndex(
                name: "IX_cuvex_cuvex_id_source",
                schema: "materials",
                table: "cuvex_course_version",
                column: "cuvex_id_source");

            migrationBuilder.CreateIndex(
                name: "IX_cuvex_cuvex_language",
                schema: "materials",
                table: "cuvex_course_version",
                column: "cuvex_language");

            migrationBuilder.CreateIndex(
                name: "UQ_cuvex_courx_id_cuvex_language_cuvex_version_no",
                schema: "materials",
                table: "cuvex_course_version",
                columns: new[] { "courx_id", "cuvex_language", "cuvex_version_no" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_cuvex_courx_id_cuvex_language_published",
                schema: "materials",
                table: "cuvex_course_version",
                columns: new[] { "courx_id", "cuvex_language" },
                unique: true,
                filter: "[cuvex_state] = 'published'");

            migrationBuilder.CreateIndex(
                name: "IX_cvexp_cvexp_experience_code",
                schema: "materials",
                table: "cvexp_content_version_experience",
                column: "cvexp_experience_code");

            migrationBuilder.CreateIndex(
                name: "UQ_cvexp_covex_id_cvexp_experience_code",
                schema: "materials",
                table: "cvexp_content_version_experience",
                columns: new[] { "covex_id", "cvexp_experience_code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_cvfol_covex_id",
                schema: "materials",
                table: "cvfol_content_version_follow_up",
                column: "covex_id");

            migrationBuilder.CreateIndex(
                name: "UQ_cvmed_covex_id_cvmed_media_id",
                schema: "materials",
                table: "cvmed_content_version_media",
                columns: new[] { "covex_id", "cvmed_media_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_cvper_covex_id_cvper_person_code_cvper_role",
                schema: "materials",
                table: "cvper_content_version_person",
                columns: new[] { "covex_id", "cvper_person_code", "cvper_role" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_cvref_covex_id",
                schema: "materials",
                table: "cvref_content_version_reference",
                column: "covex_id");

            migrationBuilder.CreateIndex(
                name: "UQ_cvsrc_covex_id_cvsrc_code",
                schema: "materials",
                table: "cvsrc_content_version_source",
                columns: new[] { "covex_id", "cvsrc_code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_cvtag_covex_id_cvtag_tag_code",
                schema: "materials",
                table: "cvtag_content_version_tag",
                columns: new[] { "covex_id", "cvtag_tag_code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_enrol_enrol_user_id_enrol_course_id",
                schema: "materials",
                table: "enrol_enrollment",
                columns: new[] { "enrol_user_id", "enrol_course_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_favor_favor_user_id_favor_content_id",
                schema: "materials",
                table: "favor_favorite",
                columns: new[] { "favor_user_id", "favor_content_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InboxState_Delivered",
                schema: "materials",
                table: "InboxState",
                column: "Delivered");

            migrationBuilder.CreateIndex(
                name: "IX_lesso_contx_id",
                schema: "materials",
                table: "lesso_lesson",
                column: "contx_id");

            migrationBuilder.CreateIndex(
                name: "IX_lesso_cumod_id",
                schema: "materials",
                table: "lesso_lesson",
                column: "cumod_id");

            migrationBuilder.CreateIndex(
                name: "UQ_lrner_lrner_user_id",
                schema: "materials",
                table: "lrner_learner",
                column: "lrner_user_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessage_EnqueueTime",
                schema: "materials",
                table: "OutboxMessage",
                column: "EnqueueTime");

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessage_ExpirationTime",
                schema: "materials",
                table: "OutboxMessage",
                column: "ExpirationTime");

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessage_InboxMessageId_InboxConsumerId_SequenceNumber",
                schema: "materials",
                table: "OutboxMessage",
                columns: new[] { "InboxMessageId", "InboxConsumerId", "SequenceNumber" },
                unique: true,
                filter: "[InboxMessageId] IS NOT NULL AND [InboxConsumerId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessage_OutboxId_SequenceNumber",
                schema: "materials",
                table: "OutboxMessage",
                columns: new[] { "OutboxId", "SequenceNumber" },
                unique: true,
                filter: "[OutboxId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_OutboxState_Created",
                schema: "materials",
                table: "OutboxState",
                column: "Created");

            migrationBuilder.CreateIndex(
                name: "UQ_pcevt_pcevt_user_id_pcevt_client_event_id",
                schema: "materials",
                table: "pcevt_processed_client_event",
                columns: new[] { "pcevt_user_id", "pcevt_client_event_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_persx_persx_language",
                schema: "materials",
                table: "persx_person",
                column: "persx_language");

            migrationBuilder.CreateIndex(
                name: "UQ_persx_persx_code_persx_language",
                schema: "materials",
                table: "persx_person",
                columns: new[] { "persx_code", "persx_language" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_tagxx_tagxx_language",
                schema: "materials",
                table: "tagxx_tag",
                column: "tagxx_language");

            migrationBuilder.CreateIndex(
                name: "UQ_tagxx_tagxx_code_tagxx_language",
                schema: "materials",
                table: "tagxx_tag",
                columns: new[] { "tagxx_code", "tagxx_language" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_termx_termx_language",
                schema: "materials",
                table: "termx_term",
                column: "termx_language");

            migrationBuilder.CreateIndex(
                name: "UQ_termx_termx_code_termx_language",
                schema: "materials",
                table: "termx_term",
                columns: new[] { "termx_code", "termx_language" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ucpos_ucpos_language",
                schema: "materials",
                table: "ucpos_user_content_position",
                column: "ucpos_language");

            migrationBuilder.CreateIndex(
                name: "IX_ucpos_ucsta_id",
                schema: "materials",
                table: "ucpos_user_content_position",
                column: "ucsta_id");

            migrationBuilder.CreateIndex(
                name: "UQ_ucpos_ucpos_user_id_ucpos_content_id_ucpos_language",
                schema: "materials",
                table: "ucpos_user_content_position",
                columns: new[] { "ucpos_user_id", "ucpos_content_id", "ucpos_language" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_ucsta_ucsta_user_id_ucsta_content_id",
                schema: "materials",
                table: "ucsta_user_content_state",
                columns: new[] { "ucsta_user_id", "ucsta_content_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_uqcom_uqcom_user_id_uqcom_quiz_id",
                schema: "materials",
                table: "uqcom_user_quiz_completion",
                columns: new[] { "uqcom_user_id", "uqcom_quiz_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_wflog_wflog_version_id_wflog_subject_kind",
                schema: "materials",
                table: "wflog_workflow_log",
                columns: new[] { "wflog_version_id", "wflog_subject_kind" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "blkst_block_state",
                schema: "materials");

            migrationBuilder.DropTable(
                name: "crate_content_rating",
                schema: "materials");

            migrationBuilder.DropTable(
                name: "cuexp_course_version_experience",
                schema: "materials");

            migrationBuilder.DropTable(
                name: "cutag_course_version_tag",
                schema: "materials");

            migrationBuilder.DropTable(
                name: "cvexp_content_version_experience",
                schema: "materials");

            migrationBuilder.DropTable(
                name: "cvfol_content_version_follow_up",
                schema: "materials");

            migrationBuilder.DropTable(
                name: "cvmed_content_version_media",
                schema: "materials");

            migrationBuilder.DropTable(
                name: "cvper_content_version_person",
                schema: "materials");

            migrationBuilder.DropTable(
                name: "cvref_content_version_reference",
                schema: "materials");

            migrationBuilder.DropTable(
                name: "cvsrc_content_version_source",
                schema: "materials");

            migrationBuilder.DropTable(
                name: "cvtag_content_version_tag",
                schema: "materials");

            migrationBuilder.DropTable(
                name: "enrol_enrollment",
                schema: "materials");

            migrationBuilder.DropTable(
                name: "favor_favorite",
                schema: "materials");

            migrationBuilder.DropTable(
                name: "lesso_lesson",
                schema: "materials");

            migrationBuilder.DropTable(
                name: "lrner_learner",
                schema: "materials");

            migrationBuilder.DropTable(
                name: "OutboxMessage",
                schema: "materials");

            migrationBuilder.DropTable(
                name: "pcevt_processed_client_event",
                schema: "materials");

            migrationBuilder.DropTable(
                name: "persx_person",
                schema: "materials");

            migrationBuilder.DropTable(
                name: "tagxx_tag",
                schema: "materials");

            migrationBuilder.DropTable(
                name: "termx_term",
                schema: "materials");

            migrationBuilder.DropTable(
                name: "ucpos_user_content_position",
                schema: "materials");

            migrationBuilder.DropTable(
                name: "uqcom_user_quiz_completion",
                schema: "materials");

            migrationBuilder.DropTable(
                name: "wflog_workflow_log",
                schema: "materials");

            migrationBuilder.DropTable(
                name: "exper_experience",
                schema: "materials");

            migrationBuilder.DropTable(
                name: "covex_content_version",
                schema: "materials");

            migrationBuilder.DropTable(
                name: "cumod_course_module",
                schema: "materials");

            migrationBuilder.DropTable(
                name: "InboxState",
                schema: "materials");

            migrationBuilder.DropTable(
                name: "OutboxState",
                schema: "materials");

            migrationBuilder.DropTable(
                name: "ucsta_user_content_state",
                schema: "materials");

            migrationBuilder.DropTable(
                name: "contx_content",
                schema: "materials");

            migrationBuilder.DropTable(
                name: "cuvex_course_version",
                schema: "materials");

            migrationBuilder.DropTable(
                name: "courx_course",
                schema: "materials");

            migrationBuilder.DropTable(
                name: "langu_language",
                schema: "materials");
        }
    }
}
