using Materials.Catalog.Domain.Courses;
using Materials.Catalog.Domain.CourseVersions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Catalog.Infrastructure.Persistence.WriteModel;

internal sealed class CourseTagWriteConfiguration : IEntityTypeConfiguration<CourseTag>
{
    public void Configure(EntityTypeBuilder<CourseTag> builder)
    {
        CourseVersionChildren.Map(builder, "cutag_course_version_tag", "PK_cutag_course_version_tag", "cutag_id");
        builder.Property(x => x.Code).HasColumnName("cutag_tag_code").HasMaxLength(64);

        builder.HasIndex(CourseVersionChildren.VersionId, nameof(CourseTag.Code)).IsUnique().HasDatabaseName("UQ_cutag_cuvex_id_cutag_tag_code");
    }
}
