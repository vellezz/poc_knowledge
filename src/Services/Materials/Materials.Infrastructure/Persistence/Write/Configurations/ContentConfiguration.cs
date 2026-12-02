using Materials.Domain.Contents;
using Materials.Infrastructure.Persistence.Conversion;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ContentType = Materials.Domain.Common.ContentType;

namespace Materials.Infrastructure.Persistence.Write.Configurations;

internal sealed class ContentConfiguration : IEntityTypeConfiguration<Content>
{
    public const string SlugIndex = "UQ_contx_contx_slug";

    /// <summary>Znacznik współbieżności wiersza materiału: właściwość cieniowa, domena jej nie widzi.</summary>
    public const string RowVersion = "RowVersion";

    public void Configure(EntityTypeBuilder<Content> builder)
    {
        builder.ToTable("contx_content", "materials", t =>
        {
            t.HasCheckConstraint("CK_contx_contx_type", "[contx_type] IN ('article', 'lesson', 'audio', 'video')");
        });

        builder.HasKey(x => x.Id).HasName("PK_contx_content");

        builder.Property(x => x.Id).HasColumnName("contx_id").HasConversion(IdConversions.ContentId).ValueGeneratedNever();
        builder.Property(x => x.Slug).HasColumnName("contx_slug").HasMaxLength(200).HasConversion(IdConversions.Slug);
        builder.Property(x => x.Type).HasColumnName("contx_type").HasMaxLength(16).HasConversion<LowercaseEnumConverter<ContentType>>();
        builder.Property(x => x.CreatedAt).HasColumnName("contx_created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("contx_updated_at");
        builder.Property(x => x.IsDeleted).HasColumnName("contx_is_deleted").HasDefaultValue(false, "DF_contx_contx_is_deleted");
        builder.Property(x => x.LastPublishedAt).HasColumnName("contx_last_published_at");
        builder.Property<byte[]>(RowVersion).HasColumnName("contx_row_version").IsRowVersion().IsRequired();

        builder.HasIndex(x => x.Slug).IsUnique().HasDatabaseName(SlugIndex);

        builder.Ignore(x => x.DomainEvents);
    }
}
