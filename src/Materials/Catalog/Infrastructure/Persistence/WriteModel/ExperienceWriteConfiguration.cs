using Materials.Catalog.Domain.Experiences;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Catalog.Infrastructure.Persistence.WriteModel;

internal sealed class ExperienceWriteConfiguration : IEntityTypeConfiguration<Experience>
{
    public const string KeyIndex = "UQ_exper_exper_code";

    public void Configure(EntityTypeBuilder<Experience> builder)
    {
        builder.ToTable("exper_experience", "catalog");

        builder.HasKey(x => x.Id).HasName("PK_exper_experience");

        builder.Property(x => x.Id).HasColumnName("exper_id").HasConversion(IdConversions.ExperienceId).ValueGeneratedNever();
        builder.Property(x => x.Code).HasColumnName("exper_code").HasMaxLength(64).HasConversion(IdConversions.DictionaryCode);
        builder.Property(x => x.Name).HasColumnName("exper_name").HasMaxLength(200);

        builder.HasIndex(x => x.Code).IsUnique().HasDatabaseName(KeyIndex);

        builder.Ignore(x => x.DomainEvents);
    }
}
