using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;
using Materials.Infrastructure.Persistence.Conversion;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReferenceKind = Materials.Domain.Common.ReferenceKind;
using ReferencePlacement = Materials.Domain.Common.ReferencePlacement;
using ReferenceRole = Materials.Domain.Common.ReferenceRole;

namespace Materials.Infrastructure.Persistence.Write.Configurations;

internal sealed class VersionReferenceConfiguration : IEntityTypeConfiguration<VersionReference>
{
    public void Configure(EntityTypeBuilder<VersionReference> builder)
    {
        ContentVersionChildren.Map(builder, "cvref_content_version_reference", "PK_cvref_content_version_reference", "cvref_id");
        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_cvref_cvref_kind", "[cvref_kind] IN ('quiz', 'exercise', 'test', 'tool', 'content', 'term')");
            t.HasCheckConstraint("CK_cvref_cvref_placement", "[cvref_placement] IN ('body', 'follow_up')");
            t.HasCheckConstraint("CK_cvref_cvref_role", "[cvref_role] IN ('checks', 'suggests')");
            t.HasCheckConstraint("CK_cvref_cvref_external_id_xor_code", "([cvref_external_id] IS NULL AND [cvref_code] IS NOT NULL) OR ([cvref_external_id] IS NOT NULL AND [cvref_code] IS NULL)");
        });
        builder.Property(x => x.Kind).HasColumnName("cvref_kind").HasMaxLength(16).HasConversion<LowercaseEnumConverter<ReferenceKind>>();
        builder.Property(x => x.ExternalId).HasColumnName("cvref_external_id");
        builder.Property(x => x.Code).HasColumnName("cvref_code").HasMaxLength(200);
        builder.Property(x => x.Placement).HasColumnName("cvref_placement").HasMaxLength(16).HasConversion<LowercaseEnumConverter<ReferencePlacement>>();
        builder.Property(x => x.Role).HasColumnName("cvref_role").HasMaxLength(16).HasConversion<LowercaseEnumConverter<ReferenceRole>>();
        builder.Property(x => x.RequiredForCompletion).HasColumnName("cvref_required_for_completion").HasDefaultValue(false, "DF_cvref_cvref_required_for_completion");

        builder.HasIndex(ContentVersionChildren.VersionId).HasDatabaseName("IX_cvref_covex_id");
    }
}
