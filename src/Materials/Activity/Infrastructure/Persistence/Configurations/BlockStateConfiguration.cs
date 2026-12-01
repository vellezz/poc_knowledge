using Materials.Activity.Infrastructure.Persistence.ReadModel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Activity.Infrastructure.Persistence.Configurations;

public sealed class BlockStateConfiguration : IEntityTypeConfiguration<BlockState>
{
    public void Configure(EntityTypeBuilder<BlockState> builder)
    {
        builder.ToTable("blkst_block_state", "activity");

        builder.HasKey(x => x.Id).HasName("PK_blkst_block_state");

        builder.Property(x => x.Id).HasColumnName("blkst_id");
        builder.Property(x => x.UserId).HasColumnName("blkst_user_id").HasMaxLength(64);
        builder.Property(x => x.ContentId).HasColumnName("blkst_content_id");
        builder.Property(x => x.BlockId).HasColumnName("blkst_block_id").HasMaxLength(BlockState.MaxIdLength);
        builder.Property(x => x.ItemId).HasColumnName("blkst_item_id").HasMaxLength(BlockState.MaxIdLength);
        builder.Property(x => x.Done).HasColumnName("blkst_done");
        builder.Property(x => x.At).HasColumnName("blkst_at");

        builder.HasIndex(x => new { x.UserId, x.ContentId, x.BlockId, x.ItemId }).IsUnique()
            .HasDatabaseName("UQ_blkst_blkst_user_id_blkst_content_id_blkst_block_id_blkst_item_id");
    }
}
