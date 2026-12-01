using Materials.Catalog.Domain.Contents;
using Materials.Catalog.Domain.ContentVersions;
using Materials.Catalog.Infrastructure.Persistence.Conversion;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PersonRole = Materials.Catalog.Domain.Common.PersonRole;

namespace Materials.Catalog.Infrastructure.Persistence.WriteModel;

internal sealed class VersionPersonWriteConfiguration : IEntityTypeConfiguration<VersionPerson>
{
    public void Configure(EntityTypeBuilder<VersionPerson> builder)
    {
        ContentVersionChildren.Map(builder, "cvper_content_version_person", "PK_cvper_content_version_person", "cvper_id");
        builder.Property(x => x.Code).HasColumnName("cvper_person_code").HasMaxLength(64);
        builder.Property(x => x.Role).HasColumnName("cvper_role").HasMaxLength(16).HasConversion<LowercaseEnumConverter<PersonRole>>();
        builder.Property(x => x.Order).HasColumnName("cvper_order");

        builder.HasIndex(ContentVersionChildren.VersionId, nameof(VersionPerson.Code), nameof(VersionPerson.Role)).IsUnique()
            .HasDatabaseName("UQ_cvper_covex_id_cvper_person_code_cvper_role");
    }
}
