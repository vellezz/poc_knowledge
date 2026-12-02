using Materials.Domain.Common;
using Materials.Infrastructure.Persistence.Read.Models;
using Materials.Infrastructure.Persistence.Conversion;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Read.Configurations;

internal sealed class ContentVersionFollowUpRowConfiguration : IEntityTypeConfiguration<ContentVersionFollowUpRow>
{
    public void Configure(EntityTypeBuilder<ContentVersionFollowUpRow> builder)
    {
        builder.ToTable("cvfol_content_version_follow_up", "materials");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("cvfol_id");
        builder.Property(x => x.VersionId).HasColumnName("covex_id");
        builder.Property(x => x.Order).HasColumnName("cvfol_order");
        builder.Property(x => x.Kind).HasColumnName("cvfol_kind").HasMaxLength(16).HasConversion<LowercaseEnumConverter<ReferenceKind>>();
        builder.Property(x => x.ExternalId).HasColumnName("cvfol_external_id");
        builder.Property(x => x.Label).HasColumnName("cvfol_label").HasMaxLength(300);
        builder.Property(x => x.Role).HasColumnName("cvfol_role").HasMaxLength(16).HasConversion<LowercaseEnumConverter<ReferenceRole>>();
        builder.Property(x => x.RequiredForCompletion).HasColumnName("cvfol_required_for_completion");

        builder.HasOne(x => x.Version).WithMany(x => x.FollowUps).HasForeignKey(x => x.VersionId);
    }
}
