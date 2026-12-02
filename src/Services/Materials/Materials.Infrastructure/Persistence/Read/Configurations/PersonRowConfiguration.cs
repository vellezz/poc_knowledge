using Materials.Infrastructure.Persistence.Read.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Read.Configurations;

internal sealed class PersonRowConfiguration : IEntityTypeConfiguration<PersonRow>
{
    public void Configure(EntityTypeBuilder<PersonRow> builder)
    {
        builder.ToTable("persx_person", "materials");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("persx_id");
        builder.Property(x => x.Code).HasColumnName("persx_code").HasMaxLength(64);
        builder.Property(x => x.Language).HasColumnName("persx_language").HasMaxLength(10);
        builder.Property(x => x.Name).HasColumnName("persx_name").HasMaxLength(200);
        builder.Property(x => x.Title).HasColumnName("persx_title").HasMaxLength(200);
        builder.Property(x => x.Bio).HasColumnName("persx_bio");
        builder.Property(x => x.PhotoMediaId).HasColumnName("persx_photo_media_id");
    }
}
