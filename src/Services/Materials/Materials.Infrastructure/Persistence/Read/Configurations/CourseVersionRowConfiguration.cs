using Materials.Domain.Common;
using Materials.Infrastructure.Persistence.Read.Models;
using Materials.Infrastructure.Persistence.Conversion;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Read.Configurations;

internal sealed class CourseVersionRowConfiguration : IEntityTypeConfiguration<CourseVersionRow>
{
    public void Configure(EntityTypeBuilder<CourseVersionRow> builder)
    {
        builder.ToTable("cuvex_course_version", "materials");
        builder.HasKey(x => x.Id);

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
        builder.Property(x => x.IsMajorChange).HasColumnName("cuvex_is_major_change");
        builder.Property(x => x.SourceVersionId).HasColumnName("cuvex_id_source");
        builder.Property(x => x.RowVersion).HasColumnName("cuvex_row_version").IsRowVersion();

        builder.HasOne(x => x.Course).WithMany(x => x.Versions).HasForeignKey(x => x.CourseId);
        builder.HasOne(x => x.SourceVersion).WithMany().HasForeignKey(x => x.SourceVersionId);
    }
}
