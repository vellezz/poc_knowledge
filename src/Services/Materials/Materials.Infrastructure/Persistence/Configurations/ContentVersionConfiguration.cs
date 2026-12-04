using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Configurations;

internal sealed class ContentVersionConfiguration : IEntityTypeConfiguration<ContentVersion>
{
    public const string PublishedIndex = "UQ_covex_contx_id_covex_language_covex_state_published";

    public const string VersionNoIndex = "UQ_covex_contx_id_covex_language_covex_version_no";

    public void Configure(EntityTypeBuilder<ContentVersion> builder)
    {
        builder.ToTable("covex_content_version");
        builder.HasKey(x => x.Id).HasName("PK_covex_content_version");
        EditorialVersionColumns.Map<ContentVersion, ContentVersionId>(builder, "covex");
        EditorialVersionColumns.MapWorkflowLog<ContentVersion, ContentVersionId>(builder, "cvlog_content_version_workflow_log", "cvlog", "covex_id");

        builder.Property(x => x.ContentId).HasColumnName("contx_id");
        builder.ComplexProperty(x => x.Completion, completion =>
        {
            completion.Property(c => c.Percent).HasColumnName("covex_completion_percent");
            completion.Property(c => c.MinSec).HasColumnName("covex_completion_min_sec");
        });
        builder.ComplexProperty(x => x.Body, body =>
        {
            body.Property(b => b.Markdown).HasColumnName("covex_body_markdown");
            body.Property(b => b.Json).HasColumnName("covex_body_json");
            body.Property(b => b.Text).HasColumnName("covex_body_text");
            body.Property(b => b.FormatVersion).HasColumnName("covex_body_format_version");
            body.Property(b => b.SchemaVersion).HasColumnName("covex_body_schema_version");
        });
        builder.Property(x => x.MinAppVersion).HasColumnName("covex_min_app_version").HasMaxLength(20);
        builder.Property(x => x.AllowOffline).HasColumnName("covex_allow_offline").HasDefaultValue(false, "DF_covex_covex_allow_offline");
        builder.Property(x => x.OfflineSizeBytes).HasColumnName("covex_offline_size_bytes");

        builder.HasMany(x => x.Experiences).WithOne().HasForeignKey(VersionChildren.VersionId).HasConstraintName("FK_cvexp_covex_id").OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(x => x.Tags).WithOne().HasForeignKey(VersionChildren.VersionId).HasConstraintName("FK_cvtag_covex_id").OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(x => x.People).WithOne().HasForeignKey(VersionChildren.VersionId).HasConstraintName("FK_cvper_covex_id").OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(x => x.Sources).WithOne().HasForeignKey(VersionChildren.VersionId).HasConstraintName("FK_cvsrc_covex_id").OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(x => x.FollowUps).WithOne().HasForeignKey(VersionChildren.VersionId).HasConstraintName("FK_cvfol_covex_id").OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(x => x.References).WithOne().HasForeignKey(VersionChildren.VersionId).HasConstraintName("FK_cvref_covex_id").OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(x => x.Media).WithOne().HasForeignKey(VersionChildren.VersionId).HasConstraintName("FK_cvmed_covex_id").OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(x => x.ChecklistItems).WithOne().HasForeignKey(VersionChildren.VersionId).HasConstraintName("FK_cvchk_covex_id").OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<Content>().WithMany().HasForeignKey(x => x.ContentId).HasConstraintName("FK_covex_contx_id").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.ContentId).HasDatabaseName("IX_covex_contx_id");
        builder.HasIndex(x => new { x.ContentId, x.Language, x.VersionNo }).IsUnique().HasDatabaseName(VersionNoIndex);
        builder.HasIndex(x => new { x.ContentId, x.Language, x.State }).IsUnique().HasDatabaseName(PublishedIndex).HasFilter("[covex_state] = 'published'");
    }
}
