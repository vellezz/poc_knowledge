using Materials.Catalog.Domain.Common;
using Materials.Catalog.Infrastructure.Persistence.Conversion;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Entities = Materials.Catalog.Infrastructure.Persistence.ReadModel;

namespace Materials.Catalog.Infrastructure.Persistence.Configurations;

public sealed class ContentVersionPersonConfiguration : IEntityTypeConfiguration<Entities.ContentVersionPerson>
{
    public void Configure(EntityTypeBuilder<Entities.ContentVersionPerson> builder)
    {
        builder.ToTable("cvper_content_version_person", "catalog", t =>
        {
            t.HasCheckConstraint("CK_cvper_cvper_role", "[cvper_role] IN ('author', 'reviewer')");
        });

        builder.HasKey(x => x.Id).HasName("PK_cvper_content_version_person");

        builder.Property(x => x.Id).HasColumnName("cvper_id");
        builder.Property(x => x.VersionId).HasColumnName("covex_id");
        builder.Property(x => x.PersonCode).HasColumnName("cvper_person_code").HasMaxLength(64);
        builder.Property(x => x.Role).HasColumnName("cvper_role").HasMaxLength(16).HasConversion<LowercaseEnumConverter<PersonRole>>();
        builder.Property(x => x.Order).HasColumnName("cvper_order");

        builder.HasOne(x => x.Version).WithMany(x => x.People).HasForeignKey(x => x.VersionId).HasConstraintName("FK_cvper_covex_id").OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.VersionId, x.PersonCode, x.Role }).IsUnique().HasDatabaseName("UQ_cvper_covex_id_cvper_person_code_cvper_role");
    }
}
