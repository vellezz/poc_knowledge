using Materials.Catalog.Domain.Common;
using Materials.Catalog.Infrastructure.Persistence.Conversion;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Entities = Materials.Catalog.Infrastructure.Persistence.ReadModel;

namespace Materials.Catalog.Infrastructure.Persistence.Configurations;

public sealed class ContentConfiguration : IEntityTypeConfiguration<Entities.Content>
{
    public void Configure(EntityTypeBuilder<Entities.Content> builder)
    {
        builder.ToTable("contx_content", "catalog", t =>
        {
            t.HasCheckConstraint("CK_contx_contx_type", "[contx_type] IN ('article', 'lesson', 'audio', 'video')");
        });

        builder.HasKey(x => x.Id).HasName("PK_contx_content");

        builder.Property(x => x.Id).HasColumnName("contx_id");
        builder.Property(x => x.Slug).HasColumnName("contx_slug").HasMaxLength(200);
        builder.Property(x => x.Type).HasColumnName("contx_type").HasMaxLength(16).HasConversion<LowercaseEnumConverter<ContentType>>();
        builder.Property(x => x.CreatedAt).HasColumnName("contx_created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("contx_updated_at");
        builder.Property(x => x.IsDeleted).HasColumnName("contx_is_deleted").HasDefaultValue(false, "DF_contx_contx_is_deleted");
        builder.Property(x => x.RowVersion).HasColumnName("contx_row_version").IsRowVersion();

        builder.HasIndex(x => x.Slug).IsUnique().HasDatabaseName("UQ_contx_contx_slug");

        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}
