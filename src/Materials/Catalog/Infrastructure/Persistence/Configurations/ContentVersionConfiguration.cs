using Materials.Catalog.Domain.Common;
using Materials.Catalog.Infrastructure.Persistence.Conversion;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Entities = Materials.Catalog.Infrastructure.Persistence.ReadModel;

namespace Materials.Catalog.Infrastructure.Persistence.Configurations;

public sealed class ContentVersionConfiguration : IEntityTypeConfiguration<Entities.ContentVersion>
{
    public void Configure(EntityTypeBuilder<Entities.ContentVersion> builder)
    {
        builder.ToTable("covex_content_version", "catalog", t =>
        {
            t.HasCheckConstraint("CK_covex_covex_state", "[covex_state] IN ('draft', 'in_review', 'approved', 'published', 'withdrawn')");
        });

        builder.HasKey(x => x.Id).HasName("PK_covex_content_version");

        builder.Property(x => x.Id).HasColumnName("covex_id");
        builder.Property(x => x.ContentId).HasColumnName("contx_id");
        builder.Property(x => x.Language).HasColumnName("covex_language").HasMaxLength(10);
        builder.Property(x => x.VersionNo).HasColumnName("covex_version_no");
        builder.Property(x => x.State).HasColumnName("covex_state").HasMaxLength(16).HasConversion<LowercaseEnumConverter<VersionState>>();
        builder.Property(x => x.Title).HasColumnName("covex_title").HasMaxLength(300);
        builder.Property(x => x.Summary).HasColumnName("covex_summary");
        builder.Property(x => x.DurationSec).HasColumnName("covex_duration_sec");
        builder.Property(x => x.Level).HasColumnName("covex_level").HasMaxLength(32);
        builder.Property(x => x.AgeBand).HasColumnName("covex_age_band").HasMaxLength(32);
        builder.Property(x => x.ReviewComment).HasColumnName("covex_review_comment");
        builder.Property(x => x.PublishedAt).HasColumnName("covex_published_at");
        builder.Property(x => x.ReviewDueAt).HasColumnName("covex_review_due_at");
        builder.Property(x => x.IsMajorChange).HasColumnName("covex_is_major_change").HasDefaultValue(false, "DF_covex_covex_is_major_change");
        builder.Property(x => x.SourceVersionId).HasColumnName("covex_id_source");
        builder.Property(x => x.CompletionPercent).HasColumnName("covex_completion_percent");
        builder.Property(x => x.CompletionMinSec).HasColumnName("covex_completion_min_sec");
        builder.Property(x => x.BodyMarkdown).HasColumnName("covex_body_markdown");
        builder.Property(x => x.BodyJson).HasColumnName("covex_body_json");
        builder.Property(x => x.BodyText).HasColumnName("covex_body_text");
        builder.Property(x => x.BodyFormatVersion).HasColumnName("covex_body_format_version");
        builder.Property(x => x.BodySchemaVersion).HasColumnName("covex_body_schema_version");
        builder.Property(x => x.MinAppVersion).HasColumnName("covex_min_app_version").HasMaxLength(20);
        builder.Property(x => x.AllowOffline).HasColumnName("covex_allow_offline").HasDefaultValue(false, "DF_covex_covex_allow_offline");
        builder.Property(x => x.OfflineSizeBytes).HasColumnName("covex_offline_size_bytes");
        builder.Property(x => x.RowVersion).HasColumnName("covex_row_version").IsRowVersion();

        builder.HasOne(x => x.Content).WithMany(x => x.Versions).HasForeignKey(x => x.ContentId).HasConstraintName("FK_covex_contx_id").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.SourceVersion).WithMany().HasForeignKey(x => x.SourceVersionId).HasConstraintName("FK_covex_covex_id_source").OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.ContentId).HasDatabaseName("IX_covex_contx_id");
        builder.HasIndex(x => x.SourceVersionId).HasDatabaseName("IX_covex_covex_id_source");
        builder.HasIndex(x => new { x.ContentId, x.Language, x.VersionNo }).IsUnique().HasDatabaseName("UQ_covex_contx_id_covex_language_covex_version_no");

        // Najwyżej jedna opublikowana wersja w linii języka. Stan jest w kluczu indeksu (nie tylko w filtrze), żeby zapis, który
        // zdejmuje jedną wersję i publikuje drugą, wykonał zmiany w tej kolejności: unikalność jest sprawdzana po każdej instrukcji.
        builder.HasIndex(x => new { x.ContentId, x.Language, x.State }).IsUnique().HasDatabaseName("UQ_covex_contx_id_covex_language_covex_state_published").HasFilter("[covex_state] = 'published'");
    }
}
