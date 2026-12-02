using Materials.Domain.Codes;
using Materials.Domain.Languages;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Write.Configurations;

internal sealed class LanguageConfiguration : IEntityTypeConfiguration<Language>
{
    public const string KeyIndex = "UQ_langu_langu_code";

    public void Configure(EntityTypeBuilder<Language> builder)
    {
        builder.ToTable("langu_language", "materials");

        builder.HasKey(x => x.Id).HasName("PK_langu_language");

        builder.Property(x => x.Id).HasColumnName("langu_id").HasConversion(IdConversions.LanguageId).ValueGeneratedNever();
        builder.Property(x => x.Code).HasColumnName("langu_code").HasMaxLength(10);
        builder.Property(x => x.Name).HasColumnName("langu_name").HasMaxLength(100);
        builder.Property(x => x.Collation).HasColumnName("langu_collation").HasMaxLength(128).HasConversion(IdConversions.Collation);

        // An alternate key, not just a unique index: dictionary foreign keys point at the code.
        builder.HasAlternateKey(x => x.Code).HasName(KeyIndex);

        builder.Ignore(x => x.DomainEvents);

        builder.HasData(
            new
            {
                Id = LanguageId.From(Guid.Parse("00000000-0000-7000-8000-00000000001a")), Code = LanguageCode.FromTrusted("pl"),
                Name = "polski", Collation = Collation.FromTrusted("Polish_100_CI_AI"),
            },
            new
            {
                Id = LanguageId.From(Guid.Parse("00000000-0000-7000-8000-00000000001b")), Code = LanguageCode.FromTrusted("en"),
                Name = "English", Collation = Collation.FromTrusted("Latin1_General_100_CI_AI"),
            });
    }
}
