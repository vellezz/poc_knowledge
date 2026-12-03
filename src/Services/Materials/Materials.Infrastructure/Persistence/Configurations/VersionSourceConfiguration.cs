using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Configurations;

internal sealed class VersionSourceConfiguration : IEntityTypeConfiguration<VersionSource>
{
    public void Configure(EntityTypeBuilder<VersionSource> builder)
    {
        VersionChildren.Map<VersionSource, ContentVersionId>(builder, "cvsrc_content_version_source", "PK_cvsrc_content_version_source", "cvsrc_id", "covex_id");
        builder.Property(x => x.Code).HasColumnName("cvsrc_code").HasMaxLength(64);
        builder.Property(x => x.Order).HasColumnName("cvsrc_order");
        builder.Property(x => x.Text).HasColumnName("cvsrc_text");
        builder.Property(x => x.Url).HasColumnName("cvsrc_url").HasMaxLength(2000);
        builder.Property(x => x.Doi).HasColumnName("cvsrc_doi").HasMaxLength(200);

        builder.HasIndex(VersionChildren.VersionId, nameof(VersionSource.Code)).IsUnique().HasDatabaseName("UQ_cvsrc_covex_id_cvsrc_code");
    }
}
