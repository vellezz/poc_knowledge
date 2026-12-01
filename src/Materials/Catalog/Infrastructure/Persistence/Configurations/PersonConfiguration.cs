using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Entities = Materials.Catalog.Infrastructure.Persistence.ReadModel;

namespace Materials.Catalog.Infrastructure.Persistence.Configurations;

public sealed class PersonConfiguration : IEntityTypeConfiguration<Entities.Person>
{
    public void Configure(EntityTypeBuilder<Entities.Person> builder)
    {
        builder.ToTable("persx_person", "catalog");

        builder.HasKey(x => x.Id).HasName("PK_persx_person");

        builder.Property(x => x.Id).HasColumnName("persx_id");
        builder.Property(x => x.Code).HasColumnName("persx_code").HasMaxLength(64);
        builder.Property(x => x.Language).HasColumnName("persx_language").HasMaxLength(10);
        builder.Property(x => x.Name).HasColumnName("persx_name").HasMaxLength(200);
        builder.Property(x => x.Title).HasColumnName("persx_title").HasMaxLength(200);
        builder.Property(x => x.Bio).HasColumnName("persx_bio");
        builder.Property(x => x.PhotoMediaId).HasColumnName("persx_photo_media_id");

        builder.HasIndex(x => new { x.Code, x.Language }).IsUnique().HasDatabaseName("UQ_persx_persx_code_persx_language");
    }
}
