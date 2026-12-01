using Materials.Catalog.Domain.Common;
using Materials.Catalog.Infrastructure.Persistence.Conversion;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Entities = Materials.Catalog.Infrastructure.Persistence.ReadModel;

namespace Materials.Catalog.Infrastructure.Persistence.Configurations;

public sealed class CourseVersionConfiguration : IEntityTypeConfiguration<Entities.CourseVersion>
{
    public void Configure(EntityTypeBuilder<Entities.CourseVersion> builder)
    {
        builder.ToTable("cuvex_course_version", "catalog", t =>
        {
            t.HasCheckConstraint("CK_cuvex_cuvex_state", "[cuvex_state] IN ('draft', 'in_review', 'approved', 'published', 'withdrawn')");
        });

        builder.HasKey(x => x.Id).HasName("PK_cuvex_course_version");

        builder.Property(x => x.Id).HasColumnName("cuvex_id");
        builder.Property(x => x.CourseId).HasColumnName("courx_id");
        builder.Property(x => x.Language).HasColumnName("cuvex_language").HasMaxLength(10);
        builder.Property(x => x.VersionNo).HasColumnName("cuvex_version_no");
        builder.Property(x => x.State).HasColumnName("cuvex_state").HasMaxLength(16).HasConversion<LowercaseEnumConverter<VersionState>>();
        builder.Property(x => x.Title).HasColumnName("cuvex_title").HasMaxLength(300);
        builder.Property(x => x.Summary).HasColumnName("cuvex_summary");
        builder.Property(x => x.DurationSec).HasColumnName("cuvex_duration_sec");
        builder.Property(x => x.Level).HasColumnName("cuvex_level").HasMaxLength(32);
        builder.Property(x => x.AgeBand).HasColumnName("cuvex_age_band").HasMaxLength(32);
        builder.Property(x => x.ReviewComment).HasColumnName("cuvex_review_comment");
        builder.Property(x => x.PublishedAt).HasColumnName("cuvex_published_at");
        builder.Property(x => x.ReviewDueAt).HasColumnName("cuvex_review_due_at");
        builder.Property(x => x.IsMajorChange).HasColumnName("cuvex_is_major_change").HasDefaultValue(false, "DF_cuvex_cuvex_is_major_change");
        builder.Property(x => x.SourceVersionId).HasColumnName("cuvex_id_source");
        builder.Property(x => x.RowVersion).HasColumnName("cuvex_row_version").IsRowVersion();

        builder.HasOne(x => x.Course).WithMany(x => x.Versions).HasForeignKey(x => x.CourseId).HasConstraintName("FK_cuvex_courx_id").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.SourceVersion).WithMany().HasForeignKey(x => x.SourceVersionId).HasConstraintName("FK_cuvex_cuvex_id_source").OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.CourseId).HasDatabaseName("IX_cuvex_courx_id");
        builder.HasIndex(x => x.SourceVersionId).HasDatabaseName("IX_cuvex_cuvex_id_source");
        builder.HasIndex(x => new { x.CourseId, x.Language, x.VersionNo }).IsUnique().HasDatabaseName("UQ_cuvex_courx_id_cuvex_language_cuvex_version_no");
        builder.HasIndex(x => new { x.CourseId, x.Language }).IsUnique().HasDatabaseName("UQ_cuvex_courx_id_cuvex_language_published").HasFilter("[cuvex_state] = 'published'");
    }
}
