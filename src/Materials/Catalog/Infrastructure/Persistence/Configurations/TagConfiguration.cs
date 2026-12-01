using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Entities = Materials.Catalog.Infrastructure.Persistence.ReadModel;

namespace Materials.Catalog.Infrastructure.Persistence.Configurations;

public sealed class TagConfiguration : IEntityTypeConfiguration<Entities.Tag>
{
    public void Configure(EntityTypeBuilder<Entities.Tag> builder)
    {
        builder.ToTable("tagxx_tag", "catalog");

        builder.HasKey(x => x.Id).HasName("PK_tagxx_tag");

        builder.Property(x => x.Id).HasColumnName("tagxx_id");
        builder.Property(x => x.Code).HasColumnName("tagxx_code").HasMaxLength(64);
        builder.Property(x => x.Language).HasColumnName("tagxx_language").HasMaxLength(10);
        builder.Property(x => x.Name).HasColumnName("tagxx_name").HasMaxLength(200);

        builder.HasIndex(x => new { x.Code, x.Language }).IsUnique().HasDatabaseName("UQ_tagxx_tagxx_code_tagxx_language");
    }
}
