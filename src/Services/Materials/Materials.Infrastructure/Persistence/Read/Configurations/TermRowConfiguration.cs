using Materials.Infrastructure.Persistence.Read.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Read.Configurations;

internal sealed class TermRowConfiguration : IEntityTypeConfiguration<TermRow>
{
    public void Configure(EntityTypeBuilder<TermRow> builder)
    {
        builder.ToTable("termx_term", "materials");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("termx_id");
        builder.Property(x => x.Code).HasColumnName("termx_code").HasMaxLength(64);
        builder.Property(x => x.Name).HasColumnName("termx_name").HasMaxLength(300);
        builder.Property(x => x.Definition).HasColumnName("termx_definition");
        builder.Property(x => x.Language).HasColumnName("termx_language").HasMaxLength(10);
        builder.Property(x => x.UpdatedAt).HasColumnName("termx_updated_at");
        builder.Property(x => x.IsDeleted).HasColumnName("termx_is_deleted");

        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}
