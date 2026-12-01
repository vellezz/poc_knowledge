using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Materials.Catalog.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "catalog");

            migrationBuilder.CreateTable(
                name: "contx_content",
                schema: "catalog",
                columns: table => new
                {
                    contx_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    contx_slug = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    contx_type = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    contx_created_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    contx_updated_at = table.Column<DateTime>(type: "datetime2", nullable: false),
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
                schema: "catalog",
                columns: table => new
                {
                    courx_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    courx_slug = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    courx_created_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    courx_updated_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    courx_is_deleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false)
                        .Annotation("Relational:DefaultConstraintName", "DF_courx_courx_is_deleted")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_courx_course", x => x.courx_id);
                });

            migrationBuilder.CreateTable(
                name: "coutb_outbox_message",
                schema: "catalog",
                columns: table => new
                {
                    coutb_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    coutb_type = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    coutb_payload = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    coutb_created_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    coutb_published_at = table.Column<DateTime>(type: "datetime2", nullable: true),
                    coutb_handled_at = table.Column<DateTime>(type: "datetime2", nullable: true),
                    coutb_sent_at = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_coutb_outbox_message", x => x.coutb_id);
                });

            migrationBuilder.CreateTable(
                name: "exper_experience",
                schema: "catalog",
                columns: table => new
                {
                    exper_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    exper_code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    exper_name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_exper_experience", x => x.exper_id);
                });

            migrationBuilder.CreateTable(
                name: "langu_language",
                schema: "catalog",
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
                });

            migrationBuilder.CreateTable(
                name: "persx_person",
                schema: "catalog",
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
                });

            migrationBuilder.CreateTable(
                name: "tagxx_tag",
                schema: "catalog",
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
                });

            migrationBuilder.CreateTable(
                name: "termx_term",
                schema: "catalog",
                columns: table => new
                {
                    termx_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    termx_code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    termx_name = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    termx_definition = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    termx_language = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    termx_updated_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    termx_is_deleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false)
                        .Annotation("Relational:DefaultConstraintName", "DF_termx_termx_is_deleted")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_termx_term", x => x.termx_id);
                });

            migrationBuilder.CreateTable(
                name: "wflog_workflow_log",
                schema: "catalog",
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
                schema: "catalog",
                columns: table => new
                {
                    covex_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    contx_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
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
                    covex_completion_percent = table.Column<int>(type: "int", nullable: true),
                    covex_completion_min_sec = table.Column<int>(type: "int", nullable: true),
                    covex_body_markdown = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    covex_body_json = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    covex_body_text = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    covex_body_format_version = table.Column<int>(type: "int", nullable: false),
                    covex_body_schema_version = table.Column<int>(type: "int", nullable: false),
                    covex_min_app_version = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    covex_allow_offline = table.Column<bool>(type: "bit", nullable: false, defaultValue: false)
                        .Annotation("Relational:DefaultConstraintName", "DF_covex_covex_allow_offline"),
                    covex_offline_size_bytes = table.Column<long>(type: "bigint", nullable: true),
                    covex_row_version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_covex_content_version", x => x.covex_id);
                    table.CheckConstraint("CK_covex_covex_state", "[covex_state] IN ('draft', 'in_review', 'approved', 'published', 'withdrawn')");
                    table.ForeignKey(
                        name: "FK_covex_contx_id",
                        column: x => x.contx_id,
                        principalSchema: "catalog",
                        principalTable: "contx_content",
                        principalColumn: "contx_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_covex_covex_id_source",
                        column: x => x.covex_id_source,
                        principalSchema: "catalog",
                        principalTable: "covex_content_version",
                        principalColumn: "covex_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "cuvex_course_version",
                schema: "catalog",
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
                        principalSchema: "catalog",
                        principalTable: "courx_course",
                        principalColumn: "courx_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_cuvex_cuvex_id_source",
                        column: x => x.cuvex_id_source,
                        principalSchema: "catalog",
                        principalTable: "cuvex_course_version",
                        principalColumn: "cuvex_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "cvexp_content_version_experience",
                schema: "catalog",
                columns: table => new
                {
                    cvexp_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    covex_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    cvexp_experience_code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cvexp_content_version_experience", x => x.cvexp_id);
                    table.ForeignKey(
                        name: "FK_cvexp_covex_id",
                        column: x => x.covex_id,
                        principalSchema: "catalog",
                        principalTable: "covex_content_version",
                        principalColumn: "covex_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "cvfol_content_version_follow_up",
                schema: "catalog",
                columns: table => new
                {
                    cvfol_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    covex_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    cvfol_order = table.Column<int>(type: "int", nullable: false),
                    cvfol_kind = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    cvfol_external_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    cvfol_label = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    cvfol_role = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    cvfol_required_for_completion = table.Column<bool>(type: "bit", nullable: false, defaultValue: false)
                        .Annotation("Relational:DefaultConstraintName", "DF_cvfol_cvfol_required_for_completion")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cvfol_content_version_follow_up", x => x.cvfol_id);
                    table.CheckConstraint("CK_cvfol_cvfol_kind", "[cvfol_kind] IN ('quiz', 'exercise', 'test', 'tool')");
                    table.CheckConstraint("CK_cvfol_cvfol_role", "[cvfol_role] IN ('checks', 'suggests')");
                    table.ForeignKey(
                        name: "FK_cvfol_covex_id",
                        column: x => x.covex_id,
                        principalSchema: "catalog",
                        principalTable: "covex_content_version",
                        principalColumn: "covex_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "cvmed_content_version_media",
                schema: "catalog",
                columns: table => new
                {
                    cvmed_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    covex_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    cvmed_media_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cvmed_content_version_media", x => x.cvmed_id);
                    table.ForeignKey(
                        name: "FK_cvmed_covex_id",
                        column: x => x.covex_id,
                        principalSchema: "catalog",
                        principalTable: "covex_content_version",
                        principalColumn: "covex_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "cvper_content_version_person",
                schema: "catalog",
                columns: table => new
                {
                    cvper_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    covex_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    cvper_person_code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    cvper_role = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    cvper_order = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cvper_content_version_person", x => x.cvper_id);
                    table.CheckConstraint("CK_cvper_cvper_role", "[cvper_role] IN ('author', 'reviewer')");
                    table.ForeignKey(
                        name: "FK_cvper_covex_id",
                        column: x => x.covex_id,
                        principalSchema: "catalog",
                        principalTable: "covex_content_version",
                        principalColumn: "covex_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "cvref_content_version_reference",
                schema: "catalog",
                columns: table => new
                {
                    cvref_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    covex_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    cvref_kind = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    cvref_external_id = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    cvref_code = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    cvref_placement = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    cvref_role = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                    cvref_required_for_completion = table.Column<bool>(type: "bit", nullable: false, defaultValue: false)
                        .Annotation("Relational:DefaultConstraintName", "DF_cvref_cvref_required_for_completion")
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
                        principalSchema: "catalog",
                        principalTable: "covex_content_version",
                        principalColumn: "covex_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "cvsrc_content_version_source",
                schema: "catalog",
                columns: table => new
                {
                    cvsrc_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    covex_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    cvsrc_code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    cvsrc_order = table.Column<int>(type: "int", nullable: false),
                    cvsrc_text = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    cvsrc_url = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    cvsrc_doi = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cvsrc_content_version_source", x => x.cvsrc_id);
                    table.ForeignKey(
                        name: "FK_cvsrc_covex_id",
                        column: x => x.covex_id,
                        principalSchema: "catalog",
                        principalTable: "covex_content_version",
                        principalColumn: "covex_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "cvtag_content_version_tag",
                schema: "catalog",
                columns: table => new
                {
                    cvtag_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    covex_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    cvtag_tag_code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cvtag_content_version_tag", x => x.cvtag_id);
                    table.ForeignKey(
                        name: "FK_cvtag_covex_id",
                        column: x => x.covex_id,
                        principalSchema: "catalog",
                        principalTable: "covex_content_version",
                        principalColumn: "covex_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "cuexp_course_version_experience",
                schema: "catalog",
                columns: table => new
                {
                    cuexp_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    cuvex_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    cuexp_experience_code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cuexp_course_version_experience", x => x.cuexp_id);
                    table.ForeignKey(
                        name: "FK_cuexp_cuvex_id",
                        column: x => x.cuvex_id,
                        principalSchema: "catalog",
                        principalTable: "cuvex_course_version",
                        principalColumn: "cuvex_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "cumod_course_module",
                schema: "catalog",
                columns: table => new
                {
                    cumod_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    cuvex_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    cumod_order = table.Column<int>(type: "int", nullable: false),
                    cumod_title = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cumod_course_module", x => x.cumod_id);
                    table.ForeignKey(
                        name: "FK_cumod_cuvex_id",
                        column: x => x.cuvex_id,
                        principalSchema: "catalog",
                        principalTable: "cuvex_course_version",
                        principalColumn: "cuvex_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "cutag_course_version_tag",
                schema: "catalog",
                columns: table => new
                {
                    cutag_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    cuvex_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    cutag_tag_code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cutag_course_version_tag", x => x.cutag_id);
                    table.ForeignKey(
                        name: "FK_cutag_cuvex_id",
                        column: x => x.cuvex_id,
                        principalSchema: "catalog",
                        principalTable: "cuvex_course_version",
                        principalColumn: "cuvex_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "lesso_lesson",
                schema: "catalog",
                columns: table => new
                {
                    lesso_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    cumod_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    lesso_order = table.Column<int>(type: "int", nullable: false),
                    contx_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_lesso_lesson", x => x.lesso_id);
                    table.ForeignKey(
                        name: "FK_lesso_contx_id",
                        column: x => x.contx_id,
                        principalSchema: "catalog",
                        principalTable: "contx_content",
                        principalColumn: "contx_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_lesso_cumod_id",
                        column: x => x.cumod_id,
                        principalSchema: "catalog",
                        principalTable: "cumod_course_module",
                        principalColumn: "cumod_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                schema: "catalog",
                table: "exper_experience",
                columns: new[] { "exper_id", "exper_code", "exper_name" },
                values: new object[,]
                {
                    { new Guid("00000000-0000-7000-8000-0000000000e1"), "mental", "Mental" },
                    { new Guid("00000000-0000-7000-8000-0000000000e2"), "fizjo", "Fizjo" }
                });

            migrationBuilder.InsertData(
                schema: "catalog",
                table: "langu_language",
                columns: new[] { "langu_id", "langu_code", "langu_collation", "langu_name" },
                values: new object[,]
                {
                    { new Guid("00000000-0000-7000-8000-00000000001a"), "pl", "Polish_100_CI_AI", "polski" },
                    { new Guid("00000000-0000-7000-8000-00000000001b"), "en", "Latin1_General_100_CI_AI", "English" }
                });

            migrationBuilder.CreateIndex(
                name: "UQ_contx_contx_slug",
                schema: "catalog",
                table: "contx_content",
                column: "contx_slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_courx_courx_slug",
                schema: "catalog",
                table: "courx_course",
                column: "courx_slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_coutb_coutb_created_at",
                schema: "catalog",
                table: "coutb_outbox_message",
                column: "coutb_created_at",
                filter: "[coutb_sent_at] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_coutb_coutb_created_at_unhandled",
                schema: "catalog",
                table: "coutb_outbox_message",
                column: "coutb_created_at",
                filter: "[coutb_handled_at] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_coutb_coutb_created_at_unpublished",
                schema: "catalog",
                table: "coutb_outbox_message",
                column: "coutb_created_at",
                filter: "[coutb_published_at] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_covex_contx_id",
                schema: "catalog",
                table: "covex_content_version",
                column: "contx_id");

            migrationBuilder.CreateIndex(
                name: "IX_covex_covex_id_source",
                schema: "catalog",
                table: "covex_content_version",
                column: "covex_id_source");

            migrationBuilder.CreateIndex(
                name: "UQ_covex_contx_id_covex_language_covex_version_no",
                schema: "catalog",
                table: "covex_content_version",
                columns: new[] { "contx_id", "covex_language", "covex_version_no" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_covex_contx_id_covex_language_covex_state_published",
                schema: "catalog",
                table: "covex_content_version",
                columns: new[] { "contx_id", "covex_language", "covex_state" },
                unique: true,
                filter: "[covex_state] = 'published'");

            migrationBuilder.CreateIndex(
                name: "UQ_cuexp_cuvex_id_cuexp_experience_code",
                schema: "catalog",
                table: "cuexp_course_version_experience",
                columns: new[] { "cuvex_id", "cuexp_experience_code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_cumod_cuvex_id",
                schema: "catalog",
                table: "cumod_course_module",
                column: "cuvex_id");

            migrationBuilder.CreateIndex(
                name: "UQ_cutag_cuvex_id_cutag_tag_code",
                schema: "catalog",
                table: "cutag_course_version_tag",
                columns: new[] { "cuvex_id", "cutag_tag_code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_cuvex_courx_id",
                schema: "catalog",
                table: "cuvex_course_version",
                column: "courx_id");

            migrationBuilder.CreateIndex(
                name: "IX_cuvex_cuvex_id_source",
                schema: "catalog",
                table: "cuvex_course_version",
                column: "cuvex_id_source");

            migrationBuilder.CreateIndex(
                name: "UQ_cuvex_courx_id_cuvex_language_cuvex_version_no",
                schema: "catalog",
                table: "cuvex_course_version",
                columns: new[] { "courx_id", "cuvex_language", "cuvex_version_no" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_cuvex_courx_id_cuvex_language_published",
                schema: "catalog",
                table: "cuvex_course_version",
                columns: new[] { "courx_id", "cuvex_language" },
                unique: true,
                filter: "[cuvex_state] = 'published'");

            migrationBuilder.CreateIndex(
                name: "UQ_cvexp_covex_id_cvexp_experience_code",
                schema: "catalog",
                table: "cvexp_content_version_experience",
                columns: new[] { "covex_id", "cvexp_experience_code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_cvfol_covex_id",
                schema: "catalog",
                table: "cvfol_content_version_follow_up",
                column: "covex_id");

            migrationBuilder.CreateIndex(
                name: "UQ_cvmed_covex_id_cvmed_media_id",
                schema: "catalog",
                table: "cvmed_content_version_media",
                columns: new[] { "covex_id", "cvmed_media_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_cvper_covex_id_cvper_person_code_cvper_role",
                schema: "catalog",
                table: "cvper_content_version_person",
                columns: new[] { "covex_id", "cvper_person_code", "cvper_role" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_cvref_covex_id",
                schema: "catalog",
                table: "cvref_content_version_reference",
                column: "covex_id");

            migrationBuilder.CreateIndex(
                name: "UQ_cvsrc_covex_id_cvsrc_code",
                schema: "catalog",
                table: "cvsrc_content_version_source",
                columns: new[] { "covex_id", "cvsrc_code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_cvtag_covex_id_cvtag_tag_code",
                schema: "catalog",
                table: "cvtag_content_version_tag",
                columns: new[] { "covex_id", "cvtag_tag_code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_exper_exper_code",
                schema: "catalog",
                table: "exper_experience",
                column: "exper_code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_langu_langu_code",
                schema: "catalog",
                table: "langu_language",
                column: "langu_code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_lesso_contx_id",
                schema: "catalog",
                table: "lesso_lesson",
                column: "contx_id");

            migrationBuilder.CreateIndex(
                name: "IX_lesso_cumod_id",
                schema: "catalog",
                table: "lesso_lesson",
                column: "cumod_id");

            migrationBuilder.CreateIndex(
                name: "UQ_persx_persx_code_persx_language",
                schema: "catalog",
                table: "persx_person",
                columns: new[] { "persx_code", "persx_language" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_tagxx_tagxx_code_tagxx_language",
                schema: "catalog",
                table: "tagxx_tag",
                columns: new[] { "tagxx_code", "tagxx_language" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_termx_termx_code_termx_language",
                schema: "catalog",
                table: "termx_term",
                columns: new[] { "termx_code", "termx_language" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_wflog_wflog_version_id_wflog_subject_kind",
                schema: "catalog",
                table: "wflog_workflow_log",
                columns: new[] { "wflog_version_id", "wflog_subject_kind" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "coutb_outbox_message",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "cuexp_course_version_experience",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "cutag_course_version_tag",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "cvexp_content_version_experience",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "cvfol_content_version_follow_up",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "cvmed_content_version_media",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "cvper_content_version_person",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "cvref_content_version_reference",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "cvsrc_content_version_source",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "cvtag_content_version_tag",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "exper_experience",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "langu_language",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "lesso_lesson",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "persx_person",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "tagxx_tag",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "termx_term",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "wflog_workflow_log",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "covex_content_version",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "cumod_course_module",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "contx_content",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "cuvex_course_version",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "courx_course",
                schema: "catalog");
        }
    }
}
