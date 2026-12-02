using Materials.Domain.Courses;
using Materials.Domain.CourseVersions;
using Materials.Domain.Experiences;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Write.Configurations;

internal sealed class CourseExperienceConfiguration : IEntityTypeConfiguration<CourseExperience>
{
    public void Configure(EntityTypeBuilder<CourseExperience> builder)
    {
        CourseVersionChildren.Map(builder, "cuexp_course_version_experience", "PK_cuexp_course_version_experience", "cuexp_id");
        builder.Property(x => x.Code).HasColumnName("cuexp_experience_code").HasMaxLength(64);

        builder.HasIndex(CourseVersionChildren.VersionId, nameof(CourseExperience.Code)).IsUnique().HasDatabaseName("UQ_cuexp_cuvex_id_cuexp_experience_code");

        builder.HasOne<Experience>().WithMany().HasForeignKey(x => x.Code).HasPrincipalKey(e => e.Code)
            .HasConstraintName("FK_cuexp_exper_code").OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(x => x.Code).HasDatabaseName("IX_cuexp_cuexp_experience_code");
    }
}
