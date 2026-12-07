using Materials.Domain.CourseVersions;
using Materials.Infrastructure.Persistence.Conversion;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReferenceKind = Materials.Domain.Common.ReferenceKind;

namespace Materials.Infrastructure.Persistence.Configurations;

internal sealed class CourseReferenceConfiguration : IEntityTypeConfiguration<CourseReference>
{
    public void Configure(EntityTypeBuilder<CourseReference> builder)
    {
        VersionChildren.Map<CourseReference, CourseVersionId>(builder, "curef_course_version_reference", "PK_curef_course_version_reference", "curef_id", "cuvex_id");
        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_curef_curef_kind", EnumCheck.In<ReferenceKind>("curef_kind"));
            t.HasCheckConstraint("CK_curef_curef_external_id_xor_code", "([curef_external_id] IS NULL AND [curef_code] IS NOT NULL) OR ([curef_external_id] IS NOT NULL AND [curef_code] IS NULL)");
        });
        builder.Property(x => x.Kind).HasColumnName("curef_kind").HasMaxLength(16).HasConversion<LowercaseEnumConverter<ReferenceKind>>();
        builder.Property(x => x.ExternalId).HasColumnName("curef_external_id");
        builder.Property(x => x.Code).HasColumnName("curef_code").HasMaxLength(200);

        builder.HasIndex(VersionChildren.VersionId).HasDatabaseName("IX_curef_cuvex_id");
    }
}
