using Materials.Catalog.Domain.Contents;
using Materials.Catalog.Domain.ContentVersions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Catalog.Infrastructure.Persistence.WriteModel;

internal sealed class VersionExperienceWriteConfiguration : IEntityTypeConfiguration<VersionExperience>
{
    public void Configure(EntityTypeBuilder<VersionExperience> builder)
    {
        ContentVersionChildren.Map(builder, "cvexp_content_version_experience", "PK_cvexp_content_version_experience", "cvexp_id");
        builder.Property(x => x.Code).HasColumnName("cvexp_experience_code").HasMaxLength(64);

        // Indeks unikalny jest w modelu, żeby przy zastępowaniu kolekcji EF usuwał stare wiersze przed wstawieniem nowych.
        builder.HasIndex(ContentVersionChildren.VersionId, nameof(VersionExperience.Code)).IsUnique().HasDatabaseName("UQ_cvexp_covex_id_cvexp_experience_code");
    }
}
