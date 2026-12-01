using Materials.Activity.Domain.Favorites;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Activity.Infrastructure.Persistence.WriteModel;

internal sealed class FavoriteWriteConfiguration : IEntityTypeConfiguration<Favorite>
{
    public void Configure(EntityTypeBuilder<Favorite> builder)
    {
        builder.ToTable("favor_favorite", "activity");

        builder.HasKey(x => x.Id).HasName("PK_favor_favorite");

        builder.Property(x => x.Id).HasColumnName("favor_id").HasConversion(IdConversions.FavoriteId).ValueGeneratedNever();
        builder.Property(x => x.UserId).HasColumnName("favor_user_id").HasMaxLength(64).HasConversion(IdConversions.UserId);
        builder.Property(x => x.ContentId).HasColumnName("favor_content_id");
        builder.Property(x => x.AddedAt).HasColumnName("favor_added_at");

        builder.HasIndex(x => new { x.UserId, x.ContentId }).IsUnique().HasDatabaseName("UQ_favor_favor_user_id_favor_content_id");

        builder.Ignore(x => x.DomainEvents);
    }
}
