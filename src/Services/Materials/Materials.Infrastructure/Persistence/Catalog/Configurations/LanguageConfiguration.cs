using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Entities = Materials.Infrastructure.Persistence.Catalog.ReadModel;

namespace Materials.Infrastructure.Persistence.Catalog.Configurations;

public sealed class LanguageConfiguration : IEntityTypeConfiguration<Entities.Language>
{
    public void Configure(EntityTypeBuilder<Entities.Language> builder)
    {
        builder.ToTable("langu_language", "catalog");

        builder.HasKey(x => x.Id).HasName("PK_langu_language");

        builder.Property(x => x.Id).HasColumnName("langu_id");
        builder.Property(x => x.Code).HasColumnName("langu_code").HasMaxLength(10);
        builder.Property(x => x.Name).HasColumnName("langu_name").HasMaxLength(100);
        builder.Property(x => x.Collation).HasColumnName("langu_collation").HasMaxLength(128);

        builder.HasIndex(x => x.Code).IsUnique().HasDatabaseName("UQ_langu_langu_code");

        builder.HasData(
            new Entities.Language { Id = Guid.Parse("00000000-0000-7000-8000-00000000001a"), Code = "pl", Name = "polski", Collation = "Polish_100_CI_AI" },
            new Entities.Language { Id = Guid.Parse("00000000-0000-7000-8000-00000000001b"), Code = "en", Name = "English", Collation = "Latin1_General_100_CI_AI" });
    }
}
