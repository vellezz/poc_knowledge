using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Entities = Materials.Infrastructure.Persistence.Catalog.ReadModel;

namespace Materials.Infrastructure.Persistence.Catalog.Configurations;

public sealed class ContentVersionExperienceConfiguration : IEntityTypeConfiguration<Entities.ContentVersionExperience>
{
    public void Configure(EntityTypeBuilder<Entities.ContentVersionExperience> builder)
    {
        builder.ToTable("cvexp_content_version_experience", "catalog");

        builder.HasKey(x => x.Id).HasName("PK_cvexp_content_version_experience");

        builder.Property(x => x.Id).HasColumnName("cvexp_id");
        builder.Property(x => x.VersionId).HasColumnName("covex_id");
        builder.Property(x => x.ExperienceCode).HasColumnName("cvexp_experience_code").HasMaxLength(64);

        builder.HasOne(x => x.Version).WithMany(x => x.Experiences).HasForeignKey(x => x.VersionId).HasConstraintName("FK_cvexp_covex_id").OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.VersionId, x.ExperienceCode }).IsUnique().HasDatabaseName("UQ_cvexp_covex_id_cvexp_experience_code");
    }
}
