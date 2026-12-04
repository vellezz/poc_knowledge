using Materials.Domain.ContentVersions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Configurations;

internal sealed class VersionChecklistItemConfiguration : IEntityTypeConfiguration<VersionChecklistItem>
{
    public void Configure(EntityTypeBuilder<VersionChecklistItem> builder)
    {
        VersionChildren.Map<VersionChecklistItem, ContentVersionId>(
            builder, "cvchk_content_version_checklist_item", "PK_cvchk_content_version_checklist_item", "cvchk_id", "covex_id");

        // Identifiers come from the body as written, and the body sets no limit on their length.
        builder.Property(x => x.BlockId).HasColumnName("cvchk_block_id");
        builder.Property(x => x.ItemId).HasColumnName("cvchk_item_id");

        builder.HasIndex(VersionChildren.VersionId).HasDatabaseName("IX_cvchk_covex_id");
    }
}
