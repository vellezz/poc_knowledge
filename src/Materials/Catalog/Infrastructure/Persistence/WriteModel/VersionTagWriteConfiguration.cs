using Materials.Catalog.Domain.Contents;
using Materials.Catalog.Domain.ContentVersions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Catalog.Infrastructure.Persistence.WriteModel;

internal sealed class VersionTagWriteConfiguration : IEntityTypeConfiguration<VersionTag>
{
    public void Configure(EntityTypeBuilder<VersionTag> builder)
    {
        ContentVersionChildren.Map(builder, "cvtag_content_version_tag", "PK_cvtag_content_version_tag", "cvtag_id");
        builder.Property(x => x.Code).HasColumnName("cvtag_tag_code").HasMaxLength(64);

        builder.HasIndex(ContentVersionChildren.VersionId, nameof(VersionTag.Code)).IsUnique().HasDatabaseName("UQ_cvtag_covex_id_cvtag_tag_code");
    }
}
