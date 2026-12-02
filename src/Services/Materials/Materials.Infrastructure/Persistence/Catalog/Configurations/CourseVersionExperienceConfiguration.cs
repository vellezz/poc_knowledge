using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Entities = Materials.Infrastructure.Persistence.Catalog.ReadModel;

namespace Materials.Infrastructure.Persistence.Catalog.Configurations;

public sealed class CourseVersionExperienceConfiguration : IEntityTypeConfiguration<Entities.CourseVersionExperience>
{
    public void Configure(EntityTypeBuilder<Entities.CourseVersionExperience> builder)
    {
        builder.ToTable("cuexp_course_version_experience", "catalog");

        builder.HasKey(x => x.Id).HasName("PK_cuexp_course_version_experience");

        builder.Property(x => x.Id).HasColumnName("cuexp_id");
        builder.Property(x => x.VersionId).HasColumnName("cuvex_id");
        builder.Property(x => x.ExperienceCode).HasColumnName("cuexp_experience_code").HasMaxLength(64);

        builder.HasOne(x => x.CourseVersion).WithMany(x => x.Experiences).HasForeignKey(x => x.VersionId).HasConstraintName("FK_cuexp_cuvex_id").OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.VersionId, x.ExperienceCode }).IsUnique().HasDatabaseName("UQ_cuexp_cuvex_id_cuexp_experience_code");
    }
}
