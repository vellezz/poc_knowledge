using Materials.Catalog.Domain.Contents;
using Materials.Catalog.Domain.ContentVersions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Catalog.Infrastructure.Persistence.WriteModel;

internal sealed class VersionSourceWriteConfiguration : IEntityTypeConfiguration<VersionSource>
{
    public void Configure(EntityTypeBuilder<VersionSource> builder)
    {
        ContentVersionChildren.Map(builder, "cvsrc_content_version_source", "PK_cvsrc_content_version_source", "cvsrc_id");
        builder.Property(x => x.Code).HasColumnName("cvsrc_code").HasMaxLength(64);
        builder.Property(x => x.Order).HasColumnName("cvsrc_order");
        builder.Property(x => x.Text).HasColumnName("cvsrc_text");
        builder.Property(x => x.Url).HasColumnName("cvsrc_url").HasMaxLength(2000);
        builder.Property(x => x.Doi).HasColumnName("cvsrc_doi").HasMaxLength(200);

        builder.HasIndex(ContentVersionChildren.VersionId, nameof(VersionSource.Code)).IsUnique().HasDatabaseName("UQ_cvsrc_covex_id_cvsrc_code");
    }
}
