using Materials.Infrastructure.Persistence.Read.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Read.Configurations;

internal sealed class ContentVersionTagRowConfiguration : IEntityTypeConfiguration<ContentVersionTagRow>
{
    public void Configure(EntityTypeBuilder<ContentVersionTagRow> builder)
    {
        builder.ToTable("cvtag_content_version_tag", "materials");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("cvtag_id");
        builder.Property(x => x.VersionId).HasColumnName("covex_id");
        builder.Property(x => x.TagCode).HasColumnName("cvtag_tag_code").HasMaxLength(64);

        builder.HasOne(x => x.Version).WithMany(x => x.Tags).HasForeignKey(x => x.VersionId);
    }
}
