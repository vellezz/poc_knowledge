using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Configurations;

internal sealed class VersionTagConfiguration : IEntityTypeConfiguration<VersionTag>
{
    public void Configure(EntityTypeBuilder<VersionTag> builder)
    {
        VersionChildren.Map<VersionTag, ContentVersionId>(builder, "cvtag_content_version_tag", "PK_cvtag_content_version_tag", "cvtag_id", "covex_id");
        builder.Property(x => x.Code).HasColumnName("cvtag_tag_code").HasMaxLength(64);

        builder.HasIndex(VersionChildren.VersionId, nameof(VersionTag.Code)).IsUnique().HasDatabaseName("UQ_cvtag_covex_id_cvtag_tag_code");
    }
}
