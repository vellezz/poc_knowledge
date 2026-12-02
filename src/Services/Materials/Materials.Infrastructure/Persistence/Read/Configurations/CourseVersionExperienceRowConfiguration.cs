using Materials.Infrastructure.Persistence.Read.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Read.Configurations;

internal sealed class CourseVersionExperienceRowConfiguration : IEntityTypeConfiguration<CourseVersionExperienceRow>
{
    public void Configure(EntityTypeBuilder<CourseVersionExperienceRow> builder)
    {
        builder.ToTable("cuexp_course_version_experience", "materials");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("cuexp_id");
        builder.Property(x => x.VersionId).HasColumnName("cuvex_id");
        builder.Property(x => x.ExperienceCode).HasColumnName("cuexp_experience_code").HasMaxLength(64);

        builder.HasOne(x => x.CourseVersion).WithMany(x => x.Experiences).HasForeignKey(x => x.VersionId);
    }
}
