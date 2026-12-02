using Materials.Domain.Common;
using Materials.Infrastructure.Persistence.Conversion;
using Materials.Infrastructure.Persistence.Read.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Read.Configurations;

internal sealed class ContentRowConfiguration : IEntityTypeConfiguration<ContentRow>
{
    public void Configure(EntityTypeBuilder<ContentRow> builder)
    {
        builder.ToTable("contx_content", "materials");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("contx_id");
        builder.Property(x => x.Slug).HasColumnName("contx_slug").HasMaxLength(200);
        builder.Property(x => x.Type).HasColumnName("contx_type").HasMaxLength(16).HasConversion<LowercaseEnumConverter<ContentType>>();
        builder.Property(x => x.CreatedAt).HasColumnName("contx_created_at");
        builder.Property(x => x.UpdatedAt).HasColumnName("contx_updated_at");
        builder.Property(x => x.IsDeleted).HasColumnName("contx_is_deleted");
        builder.Property(x => x.RowVersion).HasColumnName("contx_row_version").IsRowVersion();

        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}
