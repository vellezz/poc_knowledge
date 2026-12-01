using Materials.Catalog.Domain.Courses;
using Materials.Catalog.Domain.CourseVersions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Catalog.Infrastructure.Persistence.WriteModel;

internal sealed class CourseExperienceWriteConfiguration : IEntityTypeConfiguration<CourseExperience>
{
    public void Configure(EntityTypeBuilder<CourseExperience> builder)
    {
        CourseVersionChildren.Map(builder, "cuexp_course_version_experience", "PK_cuexp_course_version_experience", "cuexp_id");
        builder.Property(x => x.Code).HasColumnName("cuexp_experience_code").HasMaxLength(64);

        builder.HasIndex(CourseVersionChildren.VersionId, nameof(CourseExperience.Code)).IsUnique().HasDatabaseName("UQ_cuexp_cuvex_id_cuexp_experience_code");
    }
}
