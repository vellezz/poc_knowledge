using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Entities = Materials.Catalog.Infrastructure.Persistence.ReadModel;

namespace Materials.Catalog.Infrastructure.Persistence.Configurations;

public sealed class TermConfiguration : IEntityTypeConfiguration<Entities.Term>
{
    public void Configure(EntityTypeBuilder<Entities.Term> builder)
    {
        builder.ToTable("termx_term", "catalog");

        builder.HasKey(x => x.Id).HasName("PK_termx_term");

        builder.Property(x => x.Id).HasColumnName("termx_id");
        builder.Property(x => x.Code).HasColumnName("termx_code").HasMaxLength(64);
        builder.Property(x => x.Name).HasColumnName("termx_name").HasMaxLength(300);
        builder.Property(x => x.Definition).HasColumnName("termx_definition");
        builder.Property(x => x.Language).HasColumnName("termx_language").HasMaxLength(10);
        builder.Property(x => x.UpdatedAt).HasColumnName("termx_updated_at");
        builder.Property(x => x.IsDeleted).HasColumnName("termx_is_deleted").HasDefaultValue(false, "DF_termx_termx_is_deleted");

        builder.HasIndex(x => new { x.Code, x.Language }).IsUnique().HasDatabaseName("UQ_termx_termx_code_termx_language");

        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}
