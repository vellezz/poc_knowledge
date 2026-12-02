using Materials.Domain.Common;
using Materials.Infrastructure.Persistence.Read.Models;
using Materials.Infrastructure.Persistence.Conversion;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Read.Configurations;

internal sealed class ContentVersionReferenceRowConfiguration : IEntityTypeConfiguration<ContentVersionReferenceRow>
{
    public void Configure(EntityTypeBuilder<ContentVersionReferenceRow> builder)
    {
        builder.ToTable("cvref_content_version_reference", "materials");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("cvref_id");
        builder.Property(x => x.VersionId).HasColumnName("covex_id");
        builder.Property(x => x.Kind).HasColumnName("cvref_kind").HasMaxLength(16).HasConversion<LowercaseEnumConverter<ReferenceKind>>();
        builder.Property(x => x.ExternalId).HasColumnName("cvref_external_id");
        builder.Property(x => x.Code).HasColumnName("cvref_code").HasMaxLength(200);
        builder.Property(x => x.Placement).HasColumnName("cvref_placement").HasMaxLength(16).HasConversion<LowercaseEnumConverter<ReferencePlacement>>();
        builder.Property(x => x.Role).HasColumnName("cvref_role").HasMaxLength(16).HasConversion<LowercaseEnumConverter<ReferenceRole>>();
        builder.Property(x => x.RequiredForCompletion).HasColumnName("cvref_required_for_completion");

        builder.HasOne(x => x.Version).WithMany(x => x.References).HasForeignKey(x => x.VersionId);
    }
}
