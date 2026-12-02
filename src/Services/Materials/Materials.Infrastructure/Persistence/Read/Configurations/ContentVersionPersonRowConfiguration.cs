using Materials.Domain.Common;
using Materials.Infrastructure.Persistence.Read.Models;
using Materials.Infrastructure.Persistence.Conversion;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Read.Configurations;

internal sealed class ContentVersionPersonRowConfiguration : IEntityTypeConfiguration<ContentVersionPersonRow>
{
    public void Configure(EntityTypeBuilder<ContentVersionPersonRow> builder)
    {
        builder.ToTable("cvper_content_version_person", "materials");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("cvper_id");
        builder.Property(x => x.VersionId).HasColumnName("covex_id");
        builder.Property(x => x.PersonCode).HasColumnName("cvper_person_code").HasMaxLength(64);
        builder.Property(x => x.Role).HasColumnName("cvper_role").HasMaxLength(16).HasConversion<LowercaseEnumConverter<PersonRole>>();
        builder.Property(x => x.Order).HasColumnName("cvper_order");

        builder.HasOne(x => x.Version).WithMany(x => x.People).HasForeignKey(x => x.VersionId);
    }
}
