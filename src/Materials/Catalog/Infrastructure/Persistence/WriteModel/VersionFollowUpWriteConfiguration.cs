using Materials.Catalog.Domain.Contents;
using Materials.Catalog.Domain.ContentVersions;
using Materials.Catalog.Infrastructure.Persistence.Conversion;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReferenceKind = Materials.Catalog.Domain.Common.ReferenceKind;
using ReferenceRole = Materials.Catalog.Domain.Common.ReferenceRole;

namespace Materials.Catalog.Infrastructure.Persistence.WriteModel;

internal sealed class VersionFollowUpWriteConfiguration : IEntityTypeConfiguration<VersionFollowUp>
{
    public void Configure(EntityTypeBuilder<VersionFollowUp> builder)
    {
        ContentVersionChildren.Map(builder, "cvfol_content_version_follow_up", "PK_cvfol_content_version_follow_up", "cvfol_id");
        builder.Property(x => x.Order).HasColumnName("cvfol_order");
        builder.Property(x => x.Kind).HasColumnName("cvfol_kind").HasMaxLength(16).HasConversion<LowercaseEnumConverter<ReferenceKind>>();
        builder.Property(x => x.ExternalId).HasColumnName("cvfol_external_id");
        builder.Property(x => x.Label).HasColumnName("cvfol_label").HasMaxLength(300);
        builder.Property(x => x.Role).HasColumnName("cvfol_role").HasMaxLength(16).HasConversion<LowercaseEnumConverter<ReferenceRole>>();
        builder.Property(x => x.RequiredForCompletion).HasColumnName("cvfol_required_for_completion").HasDefaultValue(false, "DF_cvfol_cvfol_required_for_completion");
    }
}
