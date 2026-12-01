using Materials.Catalog.Domain.Contents;
using Materials.Catalog.Domain.ContentVersions;
using Materials.Catalog.Infrastructure.Persistence.Conversion;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReferenceKind = Materials.Catalog.Domain.Common.ReferenceKind;
using ReferencePlacement = Materials.Catalog.Domain.Common.ReferencePlacement;
using ReferenceRole = Materials.Catalog.Domain.Common.ReferenceRole;

namespace Materials.Catalog.Infrastructure.Persistence.WriteModel;

internal sealed class VersionReferenceWriteConfiguration : IEntityTypeConfiguration<VersionReference>
{
    public void Configure(EntityTypeBuilder<VersionReference> builder)
    {
        ContentVersionChildren.Map(builder, "cvref_content_version_reference", "PK_cvref_content_version_reference", "cvref_id");
        builder.Property(x => x.Kind).HasColumnName("cvref_kind").HasMaxLength(16).HasConversion<LowercaseEnumConverter<ReferenceKind>>();
        builder.Property(x => x.ExternalId).HasColumnName("cvref_external_id");
        builder.Property(x => x.Code).HasColumnName("cvref_code").HasMaxLength(200);
        builder.Property(x => x.Placement).HasColumnName("cvref_placement").HasMaxLength(16).HasConversion<LowercaseEnumConverter<ReferencePlacement>>();
        builder.Property(x => x.Role).HasColumnName("cvref_role").HasMaxLength(16).HasConversion<LowercaseEnumConverter<ReferenceRole>>();
        builder.Property(x => x.RequiredForCompletion).HasColumnName("cvref_required_for_completion").HasDefaultValue(false, "DF_cvref_cvref_required_for_completion");
    }
}
