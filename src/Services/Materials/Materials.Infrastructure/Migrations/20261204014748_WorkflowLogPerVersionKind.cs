using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Materials.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class WorkflowLogPerVersionKind : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "culog_course_version_workflow_log",
                schema: "materials",
                columns: table => new
                {
                    culog_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    culog_from_state = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                    culog_to_state = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    culog_user_id = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    culog_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    culog_comment = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    cuvex_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_culog_course_version_workflow_log", x => x.culog_id);
                    table.CheckConstraint("CK_culog_culog_from_state", "[culog_from_state] IN ('draft', 'in_review', 'approved', 'published', 'withdrawn')");
                    table.CheckConstraint("CK_culog_culog_to_state", "[culog_to_state] IN ('draft', 'in_review', 'approved', 'published', 'withdrawn')");
                    table.ForeignKey(
                        name: "FK_culog_cuvex_id",
                        column: x => x.cuvex_id,
                        principalSchema: "materials",
                        principalTable: "cuvex_course_version",
                        principalColumn: "cuvex_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "cvlog_content_version_workflow_log",
                schema: "materials",
                columns: table => new
                {
                    cvlog_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    cvlog_from_state = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                    cvlog_to_state = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    cvlog_user_id = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    cvlog_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    cvlog_comment = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    covex_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cvlog_content_version_workflow_log", x => x.cvlog_id);
                    table.CheckConstraint("CK_cvlog_cvlog_from_state", "[cvlog_from_state] IN ('draft', 'in_review', 'approved', 'published', 'withdrawn')");
                    table.CheckConstraint("CK_cvlog_cvlog_to_state", "[cvlog_to_state] IN ('draft', 'in_review', 'approved', 'published', 'withdrawn')");
                    table.ForeignKey(
                        name: "FK_cvlog_covex_id",
                        column: x => x.covex_id,
                        principalSchema: "materials",
                        principalTable: "covex_content_version",
                        principalColumn: "covex_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_culog_cuvex_id",
                schema: "materials",
                table: "culog_course_version_workflow_log",
                column: "cuvex_id");

            migrationBuilder.CreateIndex(
                name: "IX_cvlog_covex_id",
                schema: "materials",
                table: "cvlog_content_version_workflow_log",
                column: "covex_id");

            // The entries move to the table of their kind of version before the common table goes.
            migrationBuilder.Sql(
                """
                INSERT INTO [materials].[cvlog_content_version_workflow_log]
                    ([cvlog_id], [covex_id], [cvlog_from_state], [cvlog_to_state], [cvlog_user_id], [cvlog_at], [cvlog_comment])
                SELECT [wflog_id], [wflog_version_id], [wflog_from_state], [wflog_to_state], [wflog_user_id], [wflog_at], [wflog_comment]
                FROM [materials].[wflog_workflow_log]
                WHERE [wflog_subject_kind] = 'content'
                  AND [wflog_version_id] IN (SELECT [covex_id] FROM [materials].[covex_content_version]);

                INSERT INTO [materials].[culog_course_version_workflow_log]
                    ([culog_id], [cuvex_id], [culog_from_state], [culog_to_state], [culog_user_id], [culog_at], [culog_comment])
                SELECT [wflog_id], [wflog_version_id], [wflog_from_state], [wflog_to_state], [wflog_user_id], [wflog_at], [wflog_comment]
                FROM [materials].[wflog_workflow_log]
                WHERE [wflog_subject_kind] = 'course'
                  AND [wflog_version_id] IN (SELECT [cuvex_id] FROM [materials].[cuvex_course_version]);
                """);

            migrationBuilder.DropTable(
                name: "wflog_workflow_log",
                schema: "materials");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "wflog_workflow_log",
                schema: "materials",
                columns: table => new
                {
                    wflog_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    wflog_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    wflog_comment = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    wflog_from_state = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                    wflog_subject_kind = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    wflog_to_state = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    wflog_user_id = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    wflog_version_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_wflog_workflow_log", x => x.wflog_id);
                    table.CheckConstraint("CK_wflog_wflog_from_state", "[wflog_from_state] IN ('draft', 'in_review', 'approved', 'published', 'withdrawn')");
                    table.CheckConstraint("CK_wflog_wflog_subject_kind", "[wflog_subject_kind] IN ('content', 'course')");
                    table.CheckConstraint("CK_wflog_wflog_to_state", "[wflog_to_state] IN ('draft', 'in_review', 'approved', 'published', 'withdrawn')");
                });

            migrationBuilder.CreateIndex(
                name: "IX_wflog_wflog_version_id_wflog_subject_kind",
                schema: "materials",
                table: "wflog_workflow_log",
                columns: new[] { "wflog_version_id", "wflog_subject_kind" });

            migrationBuilder.Sql(
                """
                INSERT INTO [materials].[wflog_workflow_log]
                    ([wflog_id], [wflog_version_id], [wflog_subject_kind], [wflog_from_state], [wflog_to_state], [wflog_user_id], [wflog_at], [wflog_comment])
                SELECT [cvlog_id], [covex_id], 'content', [cvlog_from_state], [cvlog_to_state], [cvlog_user_id], [cvlog_at], [cvlog_comment]
                FROM [materials].[cvlog_content_version_workflow_log]
                UNION ALL
                SELECT [culog_id], [cuvex_id], 'course', [culog_from_state], [culog_to_state], [culog_user_id], [culog_at], [culog_comment]
                FROM [materials].[culog_course_version_workflow_log];
                """);

            migrationBuilder.DropTable(
                name: "culog_course_version_workflow_log",
                schema: "materials");

            migrationBuilder.DropTable(
                name: "cvlog_content_version_workflow_log",
                schema: "materials");
        }
    }
}
