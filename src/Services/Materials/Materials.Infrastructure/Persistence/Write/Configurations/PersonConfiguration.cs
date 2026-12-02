using Materials.Domain.Codes;
using Materials.Domain.Languages;
using Materials.Domain.Persons;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Write.Configurations;

internal sealed class PersonConfiguration : IEntityTypeConfiguration<Person>
{
    public const string KeyIndex = "UQ_persx_persx_code_persx_language";

    public void Configure(EntityTypeBuilder<Person> builder)
    {
        builder.ToTable("persx_person", "materials");

        builder.HasKey(x => x.Id).HasName("PK_persx_person");

        builder.Property(x => x.Id).HasColumnName("persx_id").HasConversion(IdConversions.PersonId).ValueGeneratedNever();
        builder.Property(x => x.Code).HasColumnName("persx_code").HasMaxLength(64).HasConversion(IdConversions.DictionaryCode);
        builder.Property(x => x.Language).HasColumnName("persx_language").HasMaxLength(10);
        builder.Property(x => x.Name).HasColumnName("persx_name").HasMaxLength(200);
        builder.Property(x => x.Title).HasColumnName("persx_title").HasMaxLength(200);
        builder.Property(x => x.Bio).HasColumnName("persx_bio");
        builder.Property(x => x.PhotoMediaId).HasColumnName("persx_photo_media_id");

        builder.HasIndex(x => new { x.Code, x.Language }).IsUnique().HasDatabaseName(KeyIndex);
        builder.HasOne<Language>().WithMany().HasForeignKey(x => x.Language).HasPrincipalKey(l => l.Code)
            .HasConstraintName("FK_persx_langu_code").OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(x => x.Language).HasDatabaseName("IX_persx_persx_language");

        builder.Ignore(x => x.DomainEvents);
    }
}
