using Materials.Catalog.Domain.Common;
using Materials.Catalog.Infrastructure.Persistence.Conversion;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Entities = Materials.Catalog.Infrastructure.Persistence.ReadModel;

namespace Materials.Catalog.Infrastructure.Persistence.Configurations;

public sealed class ContentVersionReferenceConfiguration : IEntityTypeConfiguration<Entities.ContentVersionReference>
{
    public void Configure(EntityTypeBuilder<Entities.ContentVersionReference> builder)
    {
        builder.ToTable("cvref_content_version_reference", "catalog", t =>
        {
            t.HasCheckConstraint("CK_cvref_cvref_kind", "[cvref_kind] IN ('quiz', 'exercise', 'test', 'tool', 'content', 'term')");
            t.HasCheckConstraint("CK_cvref_cvref_placement", "[cvref_placement] IN ('body', 'follow_up')");
            t.HasCheckConstraint("CK_cvref_cvref_role", "[cvref_role] IN ('checks', 'suggests')");
            t.HasCheckConstraint("CK_cvref_cvref_external_id_xor_code", "([cvref_external_id] IS NULL AND [cvref_code] IS NOT NULL) OR ([cvref_external_id] IS NOT NULL AND [cvref_code] IS NULL)");
        });

        builder.HasKey(x => x.Id).HasName("PK_cvref_content_version_reference");

        builder.Property(x => x.Id).HasColumnName("cvref_id");
        builder.Property(x => x.VersionId).HasColumnName("covex_id");
        builder.Property(x => x.Kind).HasColumnName("cvref_kind").HasMaxLength(16).HasConversion<LowercaseEnumConverter<ReferenceKind>>();
        builder.Property(x => x.ExternalId).HasColumnName("cvref_external_id");
        builder.Property(x => x.Code).HasColumnName("cvref_code").HasMaxLength(200);
        builder.Property(x => x.Placement).HasColumnName("cvref_placement").HasMaxLength(16).HasConversion<LowercaseEnumConverter<ReferencePlacement>>();
        builder.Property(x => x.Role).HasColumnName("cvref_role").HasMaxLength(16).HasConversion<LowercaseEnumConverter<ReferenceRole>>();
        builder.Property(x => x.RequiredForCompletion).HasColumnName("cvref_required_for_completion").HasDefaultValue(false, "DF_cvref_cvref_required_for_completion");

        builder.HasOne(x => x.Version).WithMany(x => x.References).HasForeignKey(x => x.VersionId).HasConstraintName("FK_cvref_covex_id").OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.VersionId).HasDatabaseName("IX_cvref_covex_id");
    }
}
