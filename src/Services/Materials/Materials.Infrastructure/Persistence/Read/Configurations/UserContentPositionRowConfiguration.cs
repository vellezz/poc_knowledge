using Materials.Infrastructure.Persistence.Read.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Read.Configurations;

internal sealed class UserContentPositionRowConfiguration : IEntityTypeConfiguration<UserContentPositionRow>
{
    public void Configure(EntityTypeBuilder<UserContentPositionRow> builder)
    {
        builder.ToTable("ucpos_user_content_position", "materials");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("ucpos_id");
        builder.Property(x => x.UserId).HasColumnName("ucpos_user_id").HasMaxLength(64);
        builder.Property(x => x.ContentId).HasColumnName("ucpos_content_id");
        builder.Property(x => x.Language).HasColumnName("ucpos_language").HasMaxLength(10);
        builder.Property(x => x.Position).HasColumnName("ucpos_position");
        builder.Property(x => x.UpdatedAt).HasColumnName("ucpos_updated_at");
    }
}
