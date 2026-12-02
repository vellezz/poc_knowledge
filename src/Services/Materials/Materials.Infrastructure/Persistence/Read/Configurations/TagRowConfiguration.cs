using Materials.Infrastructure.Persistence.Read.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Read.Configurations;

internal sealed class TagRowConfiguration : IEntityTypeConfiguration<TagRow>
{
    public void Configure(EntityTypeBuilder<TagRow> builder)
    {
        builder.ToTable("tagxx_tag", "materials");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("tagxx_id");
        builder.Property(x => x.Code).HasColumnName("tagxx_code").HasMaxLength(64);
        builder.Property(x => x.Language).HasColumnName("tagxx_language").HasMaxLength(10);
        builder.Property(x => x.Name).HasColumnName("tagxx_name").HasMaxLength(200);
    }
}
