using Materials.Infrastructure.Persistence.Read.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Read.Configurations;

internal sealed class ContentVersionMediaRowConfiguration : IEntityTypeConfiguration<ContentVersionMediaRow>
{
    public void Configure(EntityTypeBuilder<ContentVersionMediaRow> builder)
    {
        builder.ToTable("cvmed_content_version_media", "materials");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("cvmed_id");
        builder.Property(x => x.VersionId).HasColumnName("covex_id");
        builder.Property(x => x.MediaId).HasColumnName("cvmed_media_id");

        builder.HasOne(x => x.Version).WithMany(x => x.Media).HasForeignKey(x => x.VersionId);
    }
}
