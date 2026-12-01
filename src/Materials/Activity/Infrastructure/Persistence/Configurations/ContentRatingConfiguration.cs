using Materials.Activity.Infrastructure.Persistence.ReadModel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Activity.Infrastructure.Persistence.Configurations;

public sealed class ContentRatingConfiguration : IEntityTypeConfiguration<ContentRating>
{
    public void Configure(EntityTypeBuilder<ContentRating> builder)
    {
        builder.ToTable("crate_content_rating", "activity", t =>
        {
            t.HasCheckConstraint("CK_crate_crate_rating", "[crate_rating] BETWEEN 1 AND 5");
        });

        builder.HasKey(x => x.Id).HasName("PK_crate_content_rating");

        builder.Property(x => x.Id).HasColumnName("crate_id");
        builder.Property(x => x.UserId).HasColumnName("crate_user_id").HasMaxLength(64);
        builder.Property(x => x.ContentId).HasColumnName("crate_content_id");
        builder.Property(x => x.Rating).HasColumnName("crate_rating");
        builder.Property(x => x.At).HasColumnName("crate_at");

        builder.HasIndex(x => new { x.UserId, x.ContentId }).IsUnique().HasDatabaseName("UQ_crate_crate_user_id_crate_content_id");
    }
}
