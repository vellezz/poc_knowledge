using Materials.Domain.Contents;
using Materials.Infrastructure.Persistence.Conversion;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ContentType = Materials.Domain.Common.ContentType;

namespace Materials.Infrastructure.Persistence.Configurations;

internal sealed class ContentConfiguration : IEntityTypeConfiguration<Content>
{
    public void Configure(EntityTypeBuilder<Content> builder)
    {
        builder.ToTable("contx_content", t =>
        {
            t.HasCheckConstraint("CK_contx_contx_type", EnumCheck.In<ContentType>("contx_type"));
        });

        builder.HasKey(x => x.Id).HasName("PK_contx_content");

        builder.Property(x => x.Id).HasColumnName("contx_id").ValueGeneratedNever();
        builder.Property(x => x.Type).HasColumnName("contx_type").HasMaxLength(16).HasConversion<LowercaseEnumConverter<ContentType>>();
        builder.Property(x => x.CreatedAt).HasColumnName("contx_created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("contx_updated_at");
        builder.Property(x => x.IsDeleted).HasColumnName("contx_is_deleted").HasDefaultValue(false, "DF_contx_contx_is_deleted");
        builder.Property(x => x.LastPublishedAt).HasColumnName("contx_last_published_at");
        builder.Property<byte[]>(ShadowProperties.RowVersion).HasColumnName("contx_row_version").IsRowVersion().IsRequired();

        builder.HasQueryFilter(x => !x.IsDeleted);
        // The list in its usual order, the newest change first, is read page by page along this index.
        builder.HasIndex(x => new { x.UpdatedAt, x.Id }).HasDatabaseName("IX_contx_contx_updated_at_contx_id").HasFilter("[contx_is_deleted] = 0");
    }
}
