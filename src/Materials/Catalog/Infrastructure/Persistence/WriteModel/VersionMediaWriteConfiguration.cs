using Materials.Catalog.Domain.Contents;
using Materials.Catalog.Domain.ContentVersions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Catalog.Infrastructure.Persistence.WriteModel;

internal sealed class VersionMediaWriteConfiguration : IEntityTypeConfiguration<VersionMedia>
{
    public void Configure(EntityTypeBuilder<VersionMedia> builder)
    {
        ContentVersionChildren.Map(builder, "cvmed_content_version_media", "PK_cvmed_content_version_media", "cvmed_id");
        builder.Property(x => x.MediaId).HasColumnName("cvmed_media_id");

        builder.HasIndex(ContentVersionChildren.VersionId, nameof(VersionMedia.MediaId)).IsUnique().HasDatabaseName("UQ_cvmed_covex_id_cvmed_media_id");
    }
}
