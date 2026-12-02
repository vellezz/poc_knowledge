using Materials.Infrastructure.Persistence.Read.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Read.Configurations;

internal sealed class ContentVersionExperienceRowConfiguration : IEntityTypeConfiguration<ContentVersionExperienceRow>
{
    public void Configure(EntityTypeBuilder<ContentVersionExperienceRow> builder)
    {
        builder.ToTable("cvexp_content_version_experience", "materials");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("cvexp_id");
        builder.Property(x => x.VersionId).HasColumnName("covex_id");
        builder.Property(x => x.ExperienceCode).HasColumnName("cvexp_experience_code").HasMaxLength(64);

        builder.HasOne(x => x.Version).WithMany(x => x.Experiences).HasForeignKey(x => x.VersionId);
    }
}
