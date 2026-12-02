using Materials.Infrastructure.Persistence.Read.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Read.Configurations;

internal sealed class ContentRatingRowConfiguration : IEntityTypeConfiguration<ContentRatingRow>
{
    public void Configure(EntityTypeBuilder<ContentRatingRow> builder)
    {
        builder.ToTable("crate_content_rating", "materials");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("crate_id");
        builder.Property(x => x.UserId).HasColumnName("crate_user_id").HasMaxLength(64);
        builder.Property(x => x.ContentId).HasColumnName("crate_content_id");
        builder.Property(x => x.Rating).HasColumnName("crate_rating");
        builder.Property(x => x.At).HasColumnName("crate_at");
    }
}
