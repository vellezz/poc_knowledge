using Materials.Infrastructure.Persistence.Read.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Read.Configurations;

internal sealed class LanguageRowConfiguration : IEntityTypeConfiguration<LanguageRow>
{
    public void Configure(EntityTypeBuilder<LanguageRow> builder)
    {
        builder.ToTable("langu_language", "materials");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("langu_id");
        builder.Property(x => x.Code).HasColumnName("langu_code").HasMaxLength(10);
        builder.Property(x => x.Name).HasColumnName("langu_name").HasMaxLength(100);
        builder.Property(x => x.Collation).HasColumnName("langu_collation").HasMaxLength(128);
    }
}
