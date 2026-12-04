using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;
using Materials.Infrastructure.Persistence.Conversion;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReferenceKind = Materials.Domain.Common.ReferenceKind;
using ReferenceRole = Materials.Domain.Common.ReferenceRole;

namespace Materials.Infrastructure.Persistence.Configurations;

internal sealed class VersionFollowUpConfiguration : IEntityTypeConfiguration<VersionFollowUp>
{
    public void Configure(EntityTypeBuilder<VersionFollowUp> builder)
    {
        VersionChildren.Map<VersionFollowUp, ContentVersionId>(builder, "cvfol_content_version_follow_up", "PK_cvfol_content_version_follow_up", "cvfol_id", "covex_id");
        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_cvfol_cvfol_kind", "[cvfol_kind] IN ('quiz', 'exercise', 'test', 'tool')");
            t.HasCheckConstraint("CK_cvfol_cvfol_role", EnumCheck.In<ReferenceRole>("cvfol_role"));
        });
        builder.Property(x => x.Order).HasColumnName("cvfol_order");
        builder.Property(x => x.Kind).HasColumnName("cvfol_kind").HasMaxLength(16).HasConversion<LowercaseEnumConverter<ReferenceKind>>();
        builder.Property(x => x.ExternalId).HasColumnName("cvfol_external_id");
        builder.Property(x => x.Label).HasColumnName("cvfol_label").HasMaxLength(300);
        builder.Property(x => x.Role).HasColumnName("cvfol_role").HasMaxLength(16).HasConversion<LowercaseEnumConverter<ReferenceRole>>();
        builder.Property(x => x.RequiredForCompletion).HasColumnName("cvfol_required_for_completion").HasDefaultValue(false, "DF_cvfol_cvfol_required_for_completion");

        builder.HasIndex(VersionChildren.VersionId).HasDatabaseName("IX_cvfol_covex_id");
    }
}
