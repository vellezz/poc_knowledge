using Materials.Catalog.Domain.Common;
using Materials.Catalog.Infrastructure.Persistence.Conversion;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Entities = Materials.Catalog.Infrastructure.Persistence.ReadModel;

namespace Materials.Catalog.Infrastructure.Persistence.Configurations;

public sealed class ContentVersionFollowUpConfiguration : IEntityTypeConfiguration<Entities.ContentVersionFollowUp>
{
    public void Configure(EntityTypeBuilder<Entities.ContentVersionFollowUp> builder)
    {
        builder.ToTable("cvfol_content_version_follow_up", "catalog", t =>
        {
            t.HasCheckConstraint("CK_cvfol_cvfol_kind", "[cvfol_kind] IN ('quiz', 'exercise', 'test', 'tool')");
            t.HasCheckConstraint("CK_cvfol_cvfol_role", "[cvfol_role] IN ('checks', 'suggests')");
        });

        builder.HasKey(x => x.Id).HasName("PK_cvfol_content_version_follow_up");

        builder.Property(x => x.Id).HasColumnName("cvfol_id");
        builder.Property(x => x.VersionId).HasColumnName("covex_id");
        builder.Property(x => x.Order).HasColumnName("cvfol_order");
        builder.Property(x => x.Kind).HasColumnName("cvfol_kind").HasMaxLength(16).HasConversion<LowercaseEnumConverter<ReferenceKind>>();
        builder.Property(x => x.ExternalId).HasColumnName("cvfol_external_id");
        builder.Property(x => x.Label).HasColumnName("cvfol_label").HasMaxLength(300);
        builder.Property(x => x.Role).HasColumnName("cvfol_role").HasMaxLength(16).HasConversion<LowercaseEnumConverter<ReferenceRole>>();
        builder.Property(x => x.RequiredForCompletion).HasColumnName("cvfol_required_for_completion").HasDefaultValue(false, "DF_cvfol_cvfol_required_for_completion");

        builder.HasOne(x => x.Version).WithMany(x => x.FollowUps).HasForeignKey(x => x.VersionId).HasConstraintName("FK_cvfol_covex_id").OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.VersionId).HasDatabaseName("IX_cvfol_covex_id");
    }
}
