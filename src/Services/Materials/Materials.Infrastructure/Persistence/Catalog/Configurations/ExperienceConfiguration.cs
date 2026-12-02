using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Entities = Materials.Infrastructure.Persistence.Catalog.ReadModel;

namespace Materials.Infrastructure.Persistence.Catalog.Configurations;

public sealed class ExperienceConfiguration : IEntityTypeConfiguration<Entities.Experience>
{
    public void Configure(EntityTypeBuilder<Entities.Experience> builder)
    {
        builder.ToTable("exper_experience", "catalog");

        builder.HasKey(x => x.Id).HasName("PK_exper_experience");

        builder.Property(x => x.Id).HasColumnName("exper_id");
        builder.Property(x => x.Code).HasColumnName("exper_code").HasMaxLength(64);
        builder.Property(x => x.Name).HasColumnName("exper_name").HasMaxLength(200);

        builder.HasIndex(x => x.Code).IsUnique().HasDatabaseName("UQ_exper_exper_code");

        builder.HasData(
            new Entities.Experience { Id = Guid.Parse("00000000-0000-7000-8000-0000000000e1"), Code = "mental", Name = "Mental" },
            new Entities.Experience { Id = Guid.Parse("00000000-0000-7000-8000-0000000000e2"), Code = "fizjo", Name = "Fizjo" });
    }
}
