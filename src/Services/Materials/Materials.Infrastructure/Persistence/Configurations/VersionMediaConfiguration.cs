using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Configurations;

internal sealed class VersionMediaConfiguration : IEntityTypeConfiguration<VersionMedia>
{
    public void Configure(EntityTypeBuilder<VersionMedia> builder)
    {
        VersionChildren.Map<VersionMedia, ContentVersionId>(builder, "cvmed_content_version_media", "PK_cvmed_content_version_media", "cvmed_id", "covex_id");
        builder.Property(x => x.MediaId).HasColumnName("cvmed_media_id");

        builder.HasIndex(VersionChildren.VersionId, nameof(VersionMedia.MediaId)).IsUnique().HasDatabaseName("UQ_cvmed_covex_id_cvmed_media_id");
        // "Where is this file used" starts from the file.
        builder.HasIndex(x => x.MediaId).HasDatabaseName("IX_cvmed_cvmed_media_id");
    }
}
