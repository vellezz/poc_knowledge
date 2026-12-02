using Materials.Infrastructure.Persistence.Read.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Read.Configurations;

internal sealed class BlockStateRowConfiguration : IEntityTypeConfiguration<BlockStateRow>
{
    public void Configure(EntityTypeBuilder<BlockStateRow> builder)
    {
        builder.ToTable("blkst_block_state", "materials");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("blkst_id");
        builder.Property(x => x.UserId).HasColumnName("blkst_user_id").HasMaxLength(64);
        builder.Property(x => x.ContentId).HasColumnName("blkst_content_id");
        builder.Property(x => x.BlockId).HasColumnName("blkst_block_id").HasMaxLength(200);
        builder.Property(x => x.ItemId).HasColumnName("blkst_item_id").HasMaxLength(200);
        builder.Property(x => x.Done).HasColumnName("blkst_done");
        builder.Property(x => x.At).HasColumnName("blkst_at");
    }
}
