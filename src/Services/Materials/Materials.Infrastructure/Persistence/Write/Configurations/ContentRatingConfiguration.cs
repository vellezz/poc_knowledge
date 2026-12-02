using Materials.Domain.Library.Ratings;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Write.Configurations;

internal sealed class ContentRatingConfiguration : IEntityTypeConfiguration<ContentRating>
{
    public void Configure(EntityTypeBuilder<ContentRating> builder)
    {
        builder.ToTable("crate_content_rating", "materials", t =>
        {
            t.HasCheckConstraint("CK_crate_crate_rating", "[crate_rating] BETWEEN 1 AND 5");
        });

        builder.HasKey(x => x.Id).HasName("PK_crate_content_rating");

        builder.Property(x => x.Id).HasColumnName("crate_id").HasConversion(IdConversions.ContentRatingId).ValueGeneratedNever();
        builder.Property(x => x.UserId).HasColumnName("crate_user_id").HasMaxLength(64).HasConversion(IdConversions.UserId);
        builder.Property(x => x.ContentId).HasColumnName("crate_content_id");
        builder.Property(x => x.Rating).HasColumnName("crate_rating");
        builder.Property(x => x.At).HasColumnName("crate_at");
        builder.Property<byte[]>("RowVersion").HasColumnName("crate_row_version").IsRowVersion().IsRequired();

        builder.HasIndex(x => new { x.UserId, x.ContentId }).IsUnique().HasDatabaseName("UQ_crate_crate_user_id_crate_content_id");

        builder.Ignore(x => x.DomainEvents);
    }
}
