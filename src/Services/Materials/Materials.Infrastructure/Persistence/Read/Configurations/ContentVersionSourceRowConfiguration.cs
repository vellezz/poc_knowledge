using Materials.Infrastructure.Persistence.Read.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Read.Configurations;

internal sealed class ContentVersionSourceRowConfiguration : IEntityTypeConfiguration<ContentVersionSourceRow>
{
    public void Configure(EntityTypeBuilder<ContentVersionSourceRow> builder)
    {
        builder.ToTable("cvsrc_content_version_source", "materials");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("cvsrc_id");
        builder.Property(x => x.VersionId).HasColumnName("covex_id");
        builder.Property(x => x.Code).HasColumnName("cvsrc_code").HasMaxLength(64);
        builder.Property(x => x.Order).HasColumnName("cvsrc_order");
        builder.Property(x => x.Text).HasColumnName("cvsrc_text");
        builder.Property(x => x.Url).HasColumnName("cvsrc_url").HasMaxLength(2000);
        builder.Property(x => x.Doi).HasColumnName("cvsrc_doi").HasMaxLength(200);

        builder.HasOne(x => x.Version).WithMany(x => x.Sources).HasForeignKey(x => x.VersionId);
    }
}
