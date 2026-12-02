using Materials.Infrastructure.Persistence.Read.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Read.Configurations;

internal sealed class ExperienceRowConfiguration : IEntityTypeConfiguration<ExperienceRow>
{
    public void Configure(EntityTypeBuilder<ExperienceRow> builder)
    {
        builder.ToTable("exper_experience", "materials");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("exper_id");
        builder.Property(x => x.Code).HasColumnName("exper_code").HasMaxLength(64);
        builder.Property(x => x.Name).HasColumnName("exper_name").HasMaxLength(200);
    }
}
