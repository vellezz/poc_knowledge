using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;
using Materials.Domain.Experiences;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Write.Configurations;

internal sealed class VersionExperienceConfiguration : IEntityTypeConfiguration<VersionExperience>
{
    public void Configure(EntityTypeBuilder<VersionExperience> builder)
    {
        ContentVersionChildren.Map(builder, "cvexp_content_version_experience", "PK_cvexp_content_version_experience", "cvexp_id");
        builder.Property(x => x.Code).HasColumnName("cvexp_experience_code").HasMaxLength(64);

        // Indeks unikalny jest w modelu, żeby przy zastępowaniu kolekcji EF usuwał stare wiersze przed wstawieniem nowych.
        builder.HasIndex(ContentVersionChildren.VersionId, nameof(VersionExperience.Code)).IsUnique().HasDatabaseName("UQ_cvexp_covex_id_cvexp_experience_code");

        builder.HasOne<Experience>().WithMany().HasForeignKey(x => x.Code).HasPrincipalKey(e => e.Code)
            .HasConstraintName("FK_cvexp_exper_code").OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(x => x.Code).HasDatabaseName("IX_cvexp_cvexp_experience_code");
    }
}
