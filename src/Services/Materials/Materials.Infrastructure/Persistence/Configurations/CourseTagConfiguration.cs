using Materials.Domain.Courses;
using Materials.Domain.CourseVersions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Configurations;

internal sealed class CourseTagConfiguration : IEntityTypeConfiguration<CourseTag>
{
    public void Configure(EntityTypeBuilder<CourseTag> builder)
    {
        VersionChildren.Map<CourseTag, CourseVersionId>(builder, "cutag_course_version_tag", "PK_cutag_course_version_tag", "cutag_id", "cuvex_id");
        builder.Property(x => x.Code).HasColumnName("cutag_tag_code").HasMaxLength(64);

        builder.HasIndex(VersionChildren.VersionId, nameof(CourseTag.Code)).IsUnique().HasDatabaseName("UQ_cutag_cuvex_id_cutag_tag_code");
    }
}
