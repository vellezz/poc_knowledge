using Materials.Infrastructure.Persistence.Read.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Read.Configurations;

internal sealed class FavoriteRowConfiguration : IEntityTypeConfiguration<FavoriteRow>
{
    public void Configure(EntityTypeBuilder<FavoriteRow> builder)
    {
        builder.ToTable("favor_favorite", "materials");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("favor_id");
        builder.Property(x => x.UserId).HasColumnName("favor_user_id").HasMaxLength(64);
        builder.Property(x => x.ContentId).HasColumnName("favor_content_id");
        builder.Property(x => x.AddedAt).HasColumnName("favor_added_at");
    }
}
