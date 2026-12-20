using Materials.Domain.CourseVersions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Configurations;

internal sealed class CourseMediaConfiguration : IEntityTypeConfiguration<CourseMedia>
{
    public void Configure(EntityTypeBuilder<CourseMedia> builder)
    {
        VersionChildren.Map<CourseMedia, CourseVersionId>(builder, "cumed_course_version_media", "PK_cumed_course_version_media", "cumed_id", "cuvex_id");
        builder.Property(x => x.MediaId).HasColumnName("cumed_media_id");

        builder.HasIndex(VersionChildren.VersionId, nameof(CourseMedia.MediaId)).IsUnique().HasDatabaseName("UQ_cumed_cuvex_id_cumed_media_id");
        builder.HasIndex(x => x.MediaId).HasDatabaseName("IX_cumed_cumed_media_id");
    }
}
