using Materials.Domain.Codes;
using Materials.Domain.Languages;
using Materials.Domain.Tags;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Write.Configurations;

internal sealed class TagConfiguration : IEntityTypeConfiguration<Tag>
{
    public const string KeyIndex = "UQ_tagxx_tagxx_code_tagxx_language";

    public void Configure(EntityTypeBuilder<Tag> builder)
    {
        builder.ToTable("tagxx_tag", "materials");

        builder.HasKey(x => x.Id).HasName("PK_tagxx_tag");

        builder.Property(x => x.Id).HasColumnName("tagxx_id").HasConversion(IdConversions.TagId).ValueGeneratedNever();
        builder.Property(x => x.Code).HasColumnName("tagxx_code").HasMaxLength(64).HasConversion(IdConversions.DictionaryCode);
        builder.Property(x => x.Language).HasColumnName("tagxx_language").HasMaxLength(10);
        builder.Property(x => x.Name).HasColumnName("tagxx_name").HasMaxLength(200);

        builder.HasIndex(x => new { x.Code, x.Language }).IsUnique().HasDatabaseName(KeyIndex);
        builder.HasOne<Language>().WithMany().HasForeignKey(x => x.Language).HasPrincipalKey(l => l.Code)
            .HasConstraintName("FK_tagxx_langu_code").OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(x => x.Language).HasDatabaseName("IX_tagxx_tagxx_language");

        builder.Ignore(x => x.DomainEvents);
    }
}
