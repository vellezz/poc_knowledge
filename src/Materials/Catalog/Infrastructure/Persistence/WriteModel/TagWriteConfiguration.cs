using Materials.Catalog.Domain.Tags;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Catalog.Infrastructure.Persistence.WriteModel;

internal sealed class TagWriteConfiguration : IEntityTypeConfiguration<Tag>
{
    public const string KeyIndex = "UQ_tagxx_tagxx_code_tagxx_language";

    public void Configure(EntityTypeBuilder<Tag> builder)
    {
        builder.ToTable("tagxx_tag", "catalog");

        builder.HasKey(x => x.Id).HasName("PK_tagxx_tag");

        builder.Property(x => x.Id).HasColumnName("tagxx_id").HasConversion(IdConversions.TagId).ValueGeneratedNever();
        builder.Property(x => x.Code).HasColumnName("tagxx_code").HasMaxLength(64).HasConversion(IdConversions.DictionaryCode);
        builder.Property(x => x.Language).HasColumnName("tagxx_language").HasMaxLength(10).HasConversion(IdConversions.Language);
        builder.Property(x => x.Name).HasColumnName("tagxx_name").HasMaxLength(200);

        builder.HasIndex(x => new { x.Code, x.Language }).IsUnique().HasDatabaseName(KeyIndex);

        builder.Ignore(x => x.DomainEvents);
    }
}
