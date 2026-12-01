using Materials.Catalog.Domain.Languages;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Catalog.Infrastructure.Persistence.WriteModel;

internal sealed class LanguageWriteConfiguration : IEntityTypeConfiguration<Language>
{
    public const string KeyIndex = "UQ_langu_langu_code";

    public void Configure(EntityTypeBuilder<Language> builder)
    {
        builder.ToTable("langu_language", "catalog");

        builder.HasKey(x => x.Id).HasName("PK_langu_language");

        builder.Property(x => x.Id).HasColumnName("langu_id").HasConversion(IdConversions.LanguageId).ValueGeneratedNever();
        builder.Property(x => x.Code).HasColumnName("langu_code").HasMaxLength(10).HasConversion(IdConversions.Language);
        builder.Property(x => x.Name).HasColumnName("langu_name").HasMaxLength(100);
        builder.Property(x => x.Collation).HasColumnName("langu_collation").HasMaxLength(128).HasConversion(IdConversions.Collation);

        builder.HasIndex(x => x.Code).IsUnique().HasDatabaseName(KeyIndex);

        builder.Ignore(x => x.DomainEvents);
    }
}
